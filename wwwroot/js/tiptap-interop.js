import { Editor } from 'https://esm.sh';
import StarterKit from 'https://esm.sh';
import Underline from 'https://esm.sh';
import TextAlign from 'https://esm.sh';
import TextStyle from 'https://esm.sh';
import Color from 'https://esm.sh';
import Highlight from 'https://esm.sh';
import Image from 'https://esm.sh';
import Link from 'https://esm.sh';

window.vccTiptapEditors = window.vccTiptapEditors || {};

window.initVccTiptap = (elementId, initialHtml, dotNetHelper, methodName) => {
    const container = document.getElementById(elementId);
    if (!container) return;

    if (window.vccTiptapEditors[elementId]) {
        if (container.querySelector('.ProseMirror')) return;
        window.vccTiptapEditors[elementId].destroy();
    }

    const targetKey = elementId.replace(/^tiptap-/, '');

    const editor = new Editor({
        element: container,
        extensions: [
            StarterKit.configure({ heading: { levels: [1, 2, 3, 4] } }),
            Underline,
            TextStyle,
            Color,
            Highlight.configure({ multicolor: true }),
            TextAlign.configure({ types: ['heading', 'paragraph'] }),
            Image.configure({ HTMLAttributes: { class: 'vcc-seo-img', loading: 'lazy' } }),
            Link.configure({ openOnClick: false, HTMLAttributes: { rel: 'noopener noreferrer', target: '_blank' } })
        ],
        content: initialHtml || '<p></p>',
        onUpdate: ({ editor }) => {
            if (dotNetHelper && methodName) {
                dotNetHelper.invokeMethodAsync(methodName, targetKey, editor.getHTML());
            }
        }
    });

    window.vccTiptapEditors[elementId] = editor;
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
        case 'addLink':
            const href = prompt('Nhập đường dẫn liên kết (URL):');
            if (href === '') chain.unsetLink().run();
            else if (href) chain.setLink({ href }).run();
            break;
        case 'addImage':
            const url = prompt('Nhập URL hình ảnh:');
            if (url) {
                const alt = prompt('Nhập thẻ ALT mô tả ảnh (chuẩn SEO):') || 'Vietcold Chain (VCC)';
                chain.setImage({ src: url, alt }).run();
            }
            break;
    }
};