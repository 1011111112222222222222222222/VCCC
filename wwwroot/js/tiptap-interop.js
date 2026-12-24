import { Editor } from 'https://esm.sh';
import StarterKit from 'https://esm.sh';
import Image from 'https://esm.sh';
import Link from 'https://esm.sh';
import TextAlign from 'https://esm.sh';

window.vccTiptapEditors = {};

window.initVccTiptap = (elementId, initialHtml, dotNetHelper, methodName) => {
    const container = document.getElementById(elementId);
    if (!container) return;

    // Tránh khởi tạo lại nếu editor đã tồn tại và đang focus
    if (window.vccTiptapEditors[elementId]) {
        return;
    }

    const fieldKey = elementId.replace(/^tiptap-/, '');

    const editor = new Editor({
        element: container,
        extensions: [
            StarterKit.configure({ heading: { levels: [1, 2, 3, 4] } }),
            Image.configure({ HTMLAttributes: { class: 'vcc-seo-img', loading: 'lazy' } }),
            Link.configure({ openOnClick: false, HTMLAttributes: { rel: 'noopener noreferrer', target: '_blank' } }),
            TextAlign.configure({ types: ['heading', 'paragraph'] })
        ],
        content: initialHtml || '<p>Nhập nội dung chuẩn SEO tại đây...</p>',
        onUpdate: ({ editor }) => {
            if (dotNetHelper && methodName) {
                dotNetHelper.invokeMethodAsync(methodName, fieldKey, editor.getHTML());
            }
        }
    });

    window.vccTiptapEditors[elementId] = editor;
};

window.execVccTiptapCmd = (elementId, cmd) => {
    const editor = window.vccTiptapEditors[elementId];
    if (!editor) return;

    const chain = editor.chain().focus();
    switch (cmd) {
        case 'bold': chain.toggleBold().run(); break;
        case 'italic': chain.toggleItalic().run(); break;
        case 'strike': chain.toggleStrike().run(); break;
        case 'h2': chain.toggleHeading({ level: 2 }).run(); break;
        case 'h3': chain.toggleHeading({ level: 3 }).run(); break;
        case 'bulletList': chain.toggleBulletList().run(); break;
        case 'orderedList': chain.toggleOrderedList().run(); break;
        case 'alignLeft': chain.setTextAlign('left').run(); break;
        case 'alignCenter': chain.setTextAlign('center').run(); break;
        case 'addImage':
            const url = prompt('Nhập URL hình ảnh:');
            const alt = prompt('Nhập thẻ ALT mô tả ảnh (chuẩn SEO):') || 'VCC Cold Chain & Technology';
            if (url) chain.setImage({ src: url, alt: alt }).run();
            break;
        case 'addLink':
            const href = prompt('Nhập đường dẫn URL:');
            if (href) chain.setLink({ href: href }).run();
            break;
    }
};