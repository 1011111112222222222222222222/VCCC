window.vccTiptap = {

    editors: {},

    init: async function (elementId, initialHtml, dotNetRef) {

        try {

            const [
                { Editor },
                { default: StarterKit },
                { default: Image },
                { default: Link }
            ] = await Promise.all([

                import("https://esm.sh/@tiptap/core@2"),

                import("https://esm.sh/@tiptap/starter-kit@2"),

                import("https://esm.sh/@tiptap/extension-image@2"),

                import("https://esm.sh/@tiptap/extension-link@2")

            ]);

            const host = document.getElementById(elementId);

            if (!host) {
                console.error("Khong tim thay editor:", elementId);
                return;
            }

            if (this.editors[elementId]) {
                this.editors[elementId].destroy();
            }

            const editor = new Editor({

                element: host,

                extensions: [

                    StarterKit,

                    Image.configure({
                        inline: false,
                        allowBase64: true
                    }),

                    Link.configure({
                        openOnClick: false,
                        autolink: true,
                        linkOnPaste: true
                    })

                ],

                content: initialHtml || "",

                onUpdate: ({ editor }) => {

                    dotNetRef.invokeMethodAsync(
                        "OnEditorUpdated",
                        editor.getHTML()
                    ).catch(err => {
                        console.error("Loi dong bo Blazor:", err);
                    });

                }

            });

            this.editors[elementId] = editor;

            console.log("Tiptap initialized:", elementId);

        }
        catch (err) {

            console.error("Loi khoi tao Tiptap:", err);

        }

    },

    cmd: function (elementId, action, payload) {

        const editor = this.editors[elementId];

        if (!editor) return;

        const chain = editor.chain().focus();

        switch (action) {

            case "bold":
                chain.toggleBold().run();
                break;

            case "italic":
                chain.toggleItalic().run();
                break;

            case "strike":
                chain.toggleStrike().run();
                break;

            case "h2":
                chain.toggleHeading({ level: 2 }).run();
                break;

            case "h3":
                chain.toggleHeading({ level: 3 }).run();
                break;

            case "bullet":
                chain.toggleBulletList().run();
                break;

            case "ordered":
                chain.toggleOrderedList().run();
                break;

            case "quote":
                chain.toggleBlockquote().run();
                break;

            case "image":

                if (payload) {
                    chain.setImage({ src: payload }).run();
                }

                break;

            case "link":

                if (payload) {

                    chain.setLink({ href: payload }).run();

                }
                else {

                    chain.unsetLink().run();

                }

                break;

            case "undo":
                chain.undo().run();
                break;

            case "redo":
                chain.redo().run();
                break;

        }

    },

    setContent: function (elementId, html) {

        const editor = this.editors[elementId];

        if (editor && editor.getHTML() !== (html || "")) {

            editor.commands.setContent(html || "", false);

        }

    },

    dispose: function (elementId) {

        if (this.editors[elementId]) {

            this.editors[elementId].destroy();

            delete this.editors[elementId];

        }

    }

};