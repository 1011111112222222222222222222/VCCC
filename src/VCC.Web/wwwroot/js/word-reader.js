let lastText = "";
const W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

async function inflateRaw(bytes) {
    const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream("deflate-raw"));
    return new Uint8Array(await new Response(stream).arrayBuffer());
}

// Đọc 1 mục trong file zip mà không cần tải cả file
async function readEntry(file, name) {
    const tailSize = Math.min(file.size, 65557);
    const tail = new DataView(await file.slice(file.size - tailSize).arrayBuffer());
    let eocd = -1;
    for (let i = tailSize - 22; i >= 0; i--) {
        if (tail.getUint32(i, true) === 0x06054b50) { eocd = i; break; }
    }
    if (eocd < 0) throw new Error("File không đúng định dạng Word.");

    const cdSize = tail.getUint32(eocd + 12, true);
    const cdOffset = tail.getUint32(eocd + 16, true);
    const cd = new DataView(await file.slice(cdOffset, cdOffset + cdSize).arrayBuffer());
    const decoder = new TextDecoder();

    let p = 0;
    while (p + 46 <= cd.byteLength && cd.getUint32(p, true) === 0x02014b50) {
        const method = cd.getUint16(p + 10, true);
        const compSize = cd.getUint32(p + 20, true);
        const nameLen = cd.getUint16(p + 28, true);
        const extraLen = cd.getUint16(p + 30, true);
        const commentLen = cd.getUint16(p + 32, true);
        const localOffset = cd.getUint32(p + 42, true);
        const entryName = decoder.decode(new Uint8Array(cd.buffer, p + 46, nameLen));

        if (entryName === name) {
            const lh = new DataView(await file.slice(localOffset, localOffset + 30).arrayBuffer());
            const start = localOffset + 30 + lh.getUint16(26, true) + lh.getUint16(28, true);
            const raw = new Uint8Array(await file.slice(start, start + compSize).arrayBuffer());
            return method === 0 ? raw : await inflateRaw(raw);
        }
        p += 46 + nameLen + extraLen + commentLen;
    }
    throw new Error("File không đúng định dạng Word.");
}

const els = (node, tag) => Array.from(node.getElementsByTagNameNS(W, tag));

function paragraphText(p) {
    let text = "";
    for (const n of p.getElementsByTagName("*")) {
        if (n.namespaceURI !== W) continue;
        if (n.localName === "t") text += n.textContent;
        else if (n.localName === "br") text += "\n";
        else if (n.localName === "tab" && n.parentNode?.localName === "r") text += " ";
    }
    return text;
}

function walk(parent, out) {
    for (const el of parent.children) {
        if (el.namespaceURI === W && el.localName === "p") {
            out.push(paragraphText(el) + "\n");
        } else if (el.namespaceURI === W && el.localName === "tbl") {
            for (const tr of els(el, "tr")) {
                const cells = els(tr, "tc").map(tc =>
                    els(tc, "p").map(paragraphText).join(" ").replace(/\n/g, " ").trim());
                out.push(cells.join("\t") + "\n");
            }
        } else {
            walk(el, out);
        }
    }
}

// Trả về độ dài chuỗi, Blazor lấy từng đoạn nhỏ qua hàm chunk (tránh giới hạn 32KB của SignalR)
export async function readDocx(input) {
    const file = input.files[0];
    const bytes = await readEntry(file, "word/document.xml");
    const xml = new DOMParser().parseFromString(new TextDecoder().decode(bytes), "application/xml");
    const body = xml.getElementsByTagNameNS(W, "body")[0];
    const out = [];
    walk(body, out);
    lastText = out.join("");
    return lastText.length;
}

export function chunk(start, size) {
    return lastText.substr(start, size);
}