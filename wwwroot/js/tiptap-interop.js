window.vccTiptapEditors = window.vccTiptapEditors || {};

window.initVccTiptap = function (editorId, initialHtml, dotNetRef, callbackMethod) {
    const el = document.getElementById(editorId);
    if (!el) return false;

    // Gắn thuộc tính cho phép soạn thảo trực tiếp ngay lập tức
    el.setAttribute("contenteditable", "true");
    el.style.outline = "none";
    el.style.minHeight = "200px";
    el.style.padding = "14px";
    el.style.cursor = "text";
    el.style.backgroundColor = "#ffffff";

    // Nạp nội dung ban đầu nếu chưa có hoặc đang đổi sang tab khác
    if (el.dataset.vccBound !== "true") {
        el.innerHTML = initialHtml || "<p><br></p>";
        el.dataset.vccBound = "true";

        let syncTimer = null;
        const notifyBlazor = () => {
            clearTimeout(syncTimer);
            syncTimer = setTimeout(() => {
                if (dotNetRef && callbackMethod) {
                    dotNetRef.invokeMethodAsync(callbackMethod, editorId, el.innerHTML)
                        .catch(err => console.warn("Sync Tiptap:", err));
                }
            }, 150);
        };

        el.addEventListener("input", notifyBlazor);
        el.addEventListener("blur", notifyBlazor);
        el.addEventListener("keyup", notifyBlazor);

        window.vccTiptapEditors[editorId] = {
            el: el,
            sync: notifyBlazor
        };
    } else if (initialHtml !== undefined && el.innerHTML !== initialHtml && document.activeElement !== el) {
        el.innerHTML = initialHtml || "<p><br></p>";
    }

    return true;
};

window.execVccTiptapCmd = function (editorId, cmd, value) {
    const el = document.getElementById(editorId);
    if (!el) return;
    el.focus();

    try {
        switch ((cmd || "").toLowerCase()) {
            case "undo":
                document.execCommand("undo", false, null);
                break;
            case "redo":
                document.execCommand("redo", false, null);
                break;
            case "p":
            case "paragraph":
                document.execCommand("formatBlock", false, "P");
                break;
            case "h1":
            case "h2":
            case "h3":
                document.execCommand("formatBlock", false, cmd.toUpperCase());
                break;
            case "bold":
            case "b":
                document.execCommand("bold", false, null);
                break;
            case "italic":
            case "i":
                document.execCommand("italic", false, null);
                break;
            case "underline":
            case "u":
                document.execCommand("underline", false, null);
                break;
            case "strike":
            case "s":
                document.execCommand("strikeThrough", false, null);
                break;
            case "color":
            case "forecolor":
                document.execCommand("foreColor", false, value || "#000000");
                break;
            case "bulletlist":
            case "ul":
                document.execCommand("insertUnorderedList", false, null);
                break;
            case "orderedlist":
            case "ol":
                document.execCommand("insertOrderedList", false, null);
                break;
            case "blockquote":
                document.execCommand("formatBlock", false, "BLOCKQUOTE");
                break;
            case "hr":
                document.execCommand("insertHorizontalRule", false, null);
                break;
            case "link": {
                const url = value || prompt("Nhập đường dẫn liên kết (URL):", "https://");
                if (url) document.execCommand("createLink", false, url);
                break;
            }
            case "image":
            case "img": {
                const imgUrl = value || prompt("Nhập đường dẫn hình ảnh (URL):", "https://");
                if (imgUrl) document.execCommand("insertImage", false, imgUrl);
                break;
            }
            case "clear":
                document.execCommand("removeFormat", false, null);
                break;
            default:
                document.execCommand(cmd, false, value);
                break;
        }
    } catch (e) {
        console.warn("Tiptap command error:", e);
    }

    if (window.vccTiptapEditors[editorId]) {
        window.vccTiptapEditors[editorId].sync();
    }
};
