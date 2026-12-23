window.vccTiptap = {
    editors: {},
    init: async function (elementId, initialHtml, dotNetRef) {
        try {
            const [
                { Editor },
                { default: StarterKit },
                { default: Underline },
                { default: TextAlign },
                { default: TextStyle },
                { default: Color },
                { default: Highlight },
                { default: Image },
                { default: Link },
                { default: Table },
                { default: TableRow },
                { default: TableCell },
                { default: TableHeader }
            ] = await Promise.all([
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh'),
                import('https://esm.sh')
            ]);

            const host = document.getElementById(elementId);
            if (!host) return;
            if (this.editors[elementId]) this.editors[elementId].destroy();

            this.editors[elementId] = new Editor({
                element: host,
                extensions: [
                    StarterKit,
                    Underline,
                    TextStyle,
                    Color,
                    Highlight.configure({ multicolor: true }),
                    TextAlign.configure({ types: ['heading', 'paragraph'] }),
                    Image.configure({ inline: false, allowBase64: true }),
                    Link.configure({ openOnClick: false }),
                    Table.configure({ resizable: true }),
                    TableRow,
                    TableHeader,
                    TableCell
                ],
                content: initialHtml || '',
                onUpdate: ({ editor }) => {
                    dotNetRef.invokeMethodAsync('OnEditorUpdated', editor.getHTML());
                }
            });
        } catch (err) {
            console.error('Loi khoi tao Tiptap:', err);
        }
    },
    cmd: function (elementId, action, payload) {
        const editor = this.editors[elementId];
        if (!editor) return;
        const chain = editor.chain().focus();
        switch (action) {
            case 'bold': chain.toggleBold().run(); break;
            case 'italic': chain.toggleItalic().run(); break;
            case 'underline': chain.toggleUnderline().run(); break;
            case 'strike': chain.toggleStrike().run(); break;
            case 'clearFormat': chain.unsetAllMarks().clearNodes().run(); break;
            case 'paragraph': chain.setParagraph().run(); break;
            case 'h1': chain.toggleHeading({ level: 1 }).run(); break;
            case 'h2': chain.toggleHeading({ level: 2 }).run(); break;
            case 'h3': chain.toggleHeading({ level: 3 }).run(); break;
            case 'h4': chain.toggleHeading({ level: 4 }).run(); break;
            case 'alignLeft': chain.setTextAlign('left').run(); break;
            case 'alignCenter': chain.setTextAlign('center').run(); break;
            case 'alignRight': chain.setTextAlign('right').run(); break;
            case 'alignJustify': chain.setTextAlign('justify').run(); break;
            case 'color': if (payload) chain.setColor(payload).run(); break;
            case 'highlight': if (payload) chain.toggleHighlight({ color: payload }).run(); else chain.toggleHighlight().run(); break;
            case 'bullet': chain.toggleBulletList().run(); break;
            case 'ordered': chain.toggleOrderedList().run(); break;
            case 'quote': chain.toggleBlockquote().run(); break;
            case 'hr': chain.setHorizontalRule().run(); break;
            case 'table': chain.insertTable({ rows: 3, cols: 3, withHeaderRow: true }).run(); break;
            case 'addCol': chain.addColumnAfter().run(); break;
            case 'addRow': chain.addRowAfter().run(); break;
            case 'delTable': chain.deleteTable().run(); break;
            case 'image': if (payload) chain.setImage({ src: payload }).run(); break;
            case 'link': if (payload) chain.setLink({ href: payload }).run(); else chain.unsetLink().run(); break;
            case 'undo': chain.undo().run(); break;
            case 'redo': chain.redo().run(); break;
        }
    },
    setContent: function (elementId, html) {
        const editor = this.editors[elementId];
        if (editor && editor.getHTML() !== (html || '')) {
            editor.commands.setContent(html || '', false);
        }
    },
    dispose: function (elementId) {
        if (this.editors[elementId]) {
            this.editors[elementId].destroy();
            delete this.editors[elementId];
        }
    }
};