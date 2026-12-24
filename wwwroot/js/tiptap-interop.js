const V = '2.11.5';
const DEPS = `?deps=@tiptap/core@${V},@tiptap/pm@${V}`;
const load = (name) => import(`https://esm.sh/@tiptap/${name}@${V}${DEPS}`);

const [core, starter, underline, textAlign, textStyle, color, highlight, image, link] = await Promise.all([
    import(`https://esm.sh/@tiptap/core@${V}?deps=@tiptap/pm@${V}`),
    load('starter-kit'), load('extension-underline'), load('extension-text-align'),
    load('extension-text-style'), load('extension-color'), load('extension-highlight'),
    load('extension-image'), load('extension-link')
]);

window.vccTiptapEditors = window.vccTiptapEditors || {};

window.initVccTiptap = (elementId, initialHtml, dotNetHelper, methodName) => {
    const container = document.getElementById(elementId);
    if (!container) return;

    const old = window.vccTiptapEditors[elementId];
    if (old) {
        if (container.querySelector('.ProseMirror')) return;
        old.destroy();
    }

    const targetKey = elementId.replace(/^tiptap-/, '');

    window.vccTiptapEditors[elementId] = new core.Editor({
        element: container,
        extensions: [
            starter.default.configure({ heading: { levels: [1, 2, 3, 4] } }),
            underline.default,
            textStyle.default,
            color.default,
            highlight.default.configure({ multicolor: true }),
            textAlign.default.configure({ types: ['heading', 'paragraph'] }),
            image.default.configure({ HTMLAttributes: { class: 'vcc-seo-img', loading: 'lazy' } }),
            link.default.configure({ openOnClick: false, HTMLAttributes: { rel: 'noopener noreferrer', target: '_blank' } })
        ],
        content: initialHtml || '<p></p>',
        onUpdate: ({ editor }) => {
            dotNetHelper?.invokeMethodAsync(methodName, targetKey, editor.getHTML());
        }
    });
};

window.execVccTiptapCmd = (elementId, cmd, val) => {
    const editor = window.vccTiptapEditors[elementId];
    if (!editor) return;
    const chain = editor.chain().focus();
    switch (cmd) {
        case 'undo': chain.undo().run(); break;
        case 'redo': chain.redo().run(); break;
        case 'paragraph': chain.setParagraph().run(); break;
        case 'h1': chain.toggleHeading({ level: 1 }).run(); break;
        case 'h2': chain.toggleHeading({ level: 2 }).run(); break;
        case 'h3': chain.toggleHeading({ level: 3 }).run(); break;
        case 'bold': chain.toggleBold().run(); break;
        case 'italic': chain.toggleItalic().run(); break;
        case 'underline': chain.toggleUnderline().run(); break;
        case 'strike': chain.toggleStrike().run(); break;
        case 'color': chain.setColor(val).run(); break;
        case 'highlight': chain.toggleHighlight({ color: val || '#fef08a' }).run(); break;
        case 'alignLeft': chain.setTextAlign('left').run(); break;
        case 'alignCenter': chain.setTextAlign('center').run(); break;
        case 'alignRight': chain.setTextAlign('right').run(); break;
        case 'alignJustify': chain.setTextAlign('justify').run(); break;
        case 'bulletList': chain.toggleBulletList().run(); break;
        case 'orderedList': chain.toggleOrderedList().run(); break;
        case 'blockquote': chain.toggleBlockquote().run(); break;
        case 'hr': chain.setHorizontalRule().run(); break;
        case 'clear': chain.unsetAllMarks().clearNodes().run(); break;
        case 'addLink': {
            const href = prompt('Nhập đường dẫn liên kết (URL):');
            if (href === '') chain.unsetLink().run();
            else if (href) chain.setLink({ href }).run();
            break;
        }
        case 'addImage': {
            const url = prompt('Nhập URL hình ảnh:');
            if (url) {
                const alt = prompt('Nhập thẻ ALT mô tả ảnh:') || 'Vietcold Chain (VCC)';
                chain.setImage({ src: url, alt }).run();
            }
            break;
        }
    }
};