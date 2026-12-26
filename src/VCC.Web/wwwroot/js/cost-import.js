// Đọc file giá vốn ngay trên trình duyệt, chỉ gửi các dòng chữ về server (không tải cả file lên).
// Dùng JSZip, SheetJS, pdf.js đã được nạp sẵn trong App.razor.
window.vccCost = (function () {
    var MAX_ROWS = 3000;
    var clean = function (v) { return String(v == null ? '' : v).replace(/\s+/g, ' ').trim(); };
    var need = function (lib, name) { if (!lib) throw new Error('Thư viện đọc ' + name + ' chưa tải xong, hãy nhấn F5.'); };

    async function excel(file) {
        need(window.XLSX, 'Excel');
        var wb = XLSX.read(await file.arrayBuffer(), { type: 'array', sheetRows: MAX_ROWS });
        var sheet = wb.Sheets[wb.SheetNames[0]];
        return XLSX.utils.sheet_to_json(sheet, { header: 1, raw: true, defval: '' }).map(function (r) {
            // Ô số làm tròn về đồng
            return r.map(function (c) { return typeof c === 'number' ? String(Math.round(c)) : clean(c); });
        });
    }

    async function word(file) {
        need(window.JSZip, 'Word');
        // Chỉ giải nén phần chữ, bỏ qua toàn bộ ảnh
        var zip = await JSZip.loadAsync(await file.arrayBuffer());
        var entry = zip.file('word/document.xml');
        if (!entry) throw new Error('File Word không hợp lệ.');
        var xml = new DOMParser().parseFromString(await entry.async('string'), 'application/xml');
        var all = function (el, tag) { return Array.from(el.getElementsByTagName('w:' + tag)); };
        var text = function (el) { return clean(all(el, 't').map(function (t) { return t.textContent; }).join('')); };
        var rows = all(xml, 'tr').map(function (tr) { return all(tr, 'tc').map(text); });
        return rows.length ? rows : all(xml, 'p').map(function (p) { return [text(p)]; });
    }

    async function pdf(file) {
        need(window.pdfjsLib, 'PDF');
        pdfjsLib.GlobalWorkerOptions.workerSrc = 'https://cdn.jsdelivr.net/npm/pdfjs-dist@3.11.174/build/pdf.worker.min.js';
        var doc = await pdfjsLib.getDocument({ data: await file.arrayBuffer(), isEvalSupported: false }).promise;
        var rows = [];
        for (var p = 1; p <= Math.min(doc.numPages, 30); p++) {
            var lines = new Map();
            (await (await doc.getPage(p)).getTextContent()).items.forEach(function (it) {
                if (!it.str.trim()) return;
                var y = Math.round(it.transform[5] / 5);
                if (!lines.has(y)) lines.set(y, []);
                lines.get(y).push(it);
            });
            Array.from(lines.keys()).sort(function (a, b) { return b - a; }).forEach(function (y) {
                var cells = [], end = null;
                lines.get(y).sort(function (a, b) { return a.transform[4] - b.transform[4]; }).forEach(function (it) {
                    var x = it.transform[4];
                    if (end === null || x - end > 8) cells.push(it.str);
                    else cells[cells.length - 1] += (x - end > 1 ? ' ' : '') + it.str;
                    end = x + it.width;
                });
                rows.push(cells.map(clean));
            });
        }
        return rows;
    }

    return {
        read: async function (input) {
            var file = input && input.files && input.files[0];
            if (!file) throw new Error('Chưa chọn file.');
            if (file.size > 20 * 1024 * 1024) throw new Error('File lớn hơn 20 MB.');
            var ext = file.name.split('.').pop().toLowerCase();
            var reader = { xlsx: excel, docx: word, pdf: pdf }[ext];
            if (!reader) throw new Error('Chỉ hỗ trợ .xlsx, .docx, .pdf');
            var rows = (await reader(file))
                .map(function (r) { return r.filter(Boolean); })
                .filter(function (r) { return r.length; })
                .slice(0, MAX_ROWS);
            return { name: file.name, rows: rows };
        }
    };
})();
