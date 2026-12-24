const V = '2.27.3';
const DEPS = `?deps=@tiptap/core@${V},@tiptap/pm@${V}`;
const load = async name => (await import(`https://esm.sh/@tiptap/${name}@${V}${DEPS}`)).default;

let libs;
function loadLibs() {
    libs ??= Promise.all([
        import(`https://esm.sh/@tiptap/core@${V}?deps=@tiptap/pm@${V}`),
        load('starter-kit'), load('extension-underline'), load('extension-text-align'),
        load('extension-text-style'), load('extension-color'), load('extension-highlight'),
        load('extension-image'), load('extension-link')
    ]).catch(e => { libs = undefined; throw e; });
    return libs;
}

export async function create(host, html, dotnet) {
    const [core, StarterKit, Underline, TextAlign, TextStyle, Color, Highlight, Image, Link] = await loadLibs();
    const editor = new core.Editor({
        element: host,
        extensions: [
            StarterKit, Underline, TextStyle, Color,
            Highlight.configure({ multicolor: true }),
            TextAlign.configure({ types: ['heading', 'paragraph'] }),
            Image.configure({ allowBase64: true, HTMLAttributes: { loading: 'lazy' } }),
            Link.configure({ openOnClick: false })
        ],
        content: html || '',
        onUpdate: ({ editor }) => dotnet.invokeMethodAsync('OnHtml', editor.isEmpty ? '' : editor.getHTML())
    });

    return {
        run(cmd, value) {
            const c = editor.chain().focus();
            const actions = {
                undo: () => c.undo(), redo: () => c.redo(), paragraph: () => c.setParagraph(),
                h1: () => c.toggleHeading({ level: 1 }), h2: () => c.toggleHeading({ level: 2 }),
                h3: () => c.toggleHeading({ level: 3 }),
                bold: () => c.toggleBold(), italic: () => c.toggleItalic(),
                underline: () => c.toggleUnderline(), strike: () => c.toggleStrike(),
                highlight: () => c.toggleHighlight({ color: '#fef08a' }),
                color: () => c.setColor(value),
                left: () => c.setTextAlign('left'), center: () => c.setTextAlign('center'),
                right: () => c.setTextAlign('right'), justify: () => c.setTextAlign('justify'),
                bullet: () => c.toggleBulletList(), ordered: () => c.toggleOrderedList(),
                quote: () => c.toggleBlockquote(), hr: () => c.setHorizontalRule(),
                clear: () => c.unsetAllMarks().clearNodes(),
                link: () => {
                    const href = prompt('Nhập URL liên kết (để trống để gỡ):');
                    if (href === null) return c;
                    return href ? c.setLink({ href }) : c.unsetLink();
                },
                image: () => {
                    const src = prompt('Nhập URL hình ảnh:');
                    return src ? c.setImage({ src, alt: prompt('Mô tả ảnh (ALT):') || '' }) : c;
                }
            };
            actions[cmd]?.().run();
        },
        destroy() { editor.destroy(); }
    };
}