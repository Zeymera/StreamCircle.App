'use strict';
// Interactive image editor powered by Toast UI Image Editor (lazy-loaded from CDN).
// Exposes globalThis.scImageEditor.openForFile(file) and .editAdminImage(url, name, eventId).
(function () {
    let _ready   = false;
    let _editor  = null;
    let _modal   = null;
    let _resolve = null;

    // Chrome blocks fetch() on data: URLs — decode the base64 payload directly.
    function _dataUrlToBlob(dataUrl) {
        const comma = dataUrl.indexOf(',');
        const mime  = dataUrl.slice(5, dataUrl.indexOf(';'));
        const raw   = atob(dataUrl.slice(comma + 1));
        const bytes = new Uint8Array(raw.length);
        for (let i = 0; i < raw.length; i++) bytes[i] = raw.charCodeAt(i);
        return new Blob([bytes], { type: mime });
    }

    function ensureReady() {
        if (_ready) return;
        if (!globalThis.tui?.ImageEditor) throw new Error('tui.ImageEditor is not loaded. Make sure tui-image-editor.min.js is included before imageEditor.js.');
        _ready = true;
    }

    function ensureModal() {
        if (_modal) return;

        const el = document.createElement('div');
        el.id = 'sc-img-editor-modal';
        el.setAttribute('role', 'dialog');
        el.setAttribute('aria-modal', 'true');
        el.style.cssText = [
            'display:none',
            'position:fixed',
            'inset:0',
            'z-index:10000',
            'background:#111',
            'flex-direction:column',
            'font-family:Inter,system-ui,sans-serif',
        ].join(';');

        el.innerHTML = `
            <div id="sc-ie-toolbar" style="display:flex;align-items:center;justify-content:space-between;
                padding:10px 14px;background:#1a1a1a;border-bottom:1px solid #2a2a2a;flex-shrink:0;">
                <span style="color:#e5e7eb;font-size:14px;font-weight:600;letter-spacing:0.02em;">Edit Photo</span>
                <div style="display:flex;gap:8px;">
                    <button id="sc-ie-cancel"
                        style="padding:7px 16px;border-radius:8px;background:#2a2a2a;color:#ccc;
                               border:1px solid #383838;cursor:pointer;font-size:13px;">
                        Cancel
                    </button>
                    <button id="sc-ie-done"
                        style="padding:7px 20px;border-radius:8px;background:#004ac6;color:#fff;
                               border:none;cursor:pointer;font-size:13px;font-weight:600;">
                        Save
                    </button>
                </div>
            </div>
            <div id="sc-ie-container" style="flex:1;min-height:0;overflow:hidden;"></div>
        `;

        document.body.appendChild(el);
        _modal = el;

        el.querySelector('#sc-ie-done').addEventListener('click',   () => _resolve?.({ action: 'done' }));
        el.querySelector('#sc-ie-cancel').addEventListener('click', () => _resolve?.({ action: 'cancel' }));
    }

    // Open the editor with an object URL and wait for user action.
    // Returns { action: 'done'|'cancel'|'error', error? }.
    // Does NOT destroy the editor — caller must destroy after exporting.
    async function openEditorForUrl(objectUrl, imageName) {
        if (_editor) { _editor.destroy(); _editor = null; }

        const toolbarH = 56;
        const w = window.innerWidth;
        const h = window.innerHeight - toolbarH;
        const container = document.getElementById('sc-ie-container');
        container.style.width  = w + 'px';
        container.style.height = h + 'px';
        _modal.style.display = 'flex';

        // Double rAF: let the browser paint the modal so the container has real
        // dimensions before fabric.js measures them to create its canvas.
        await new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)));

        try {
            _editor = new tui.ImageEditor(container, {
                includeUI: {
                    loadImage: { path: objectUrl, name: imageName || 'photo' },
                    menu: ['crop', 'flip', 'rotate', 'filter'],
                    initMenu: 'crop',
                    uiSize: { width: `${w}px`, height: `${h}px` },
                    menuBarPosition: 'bottom',
                    theme: {
                        // Remove the Toast UI branding logo (it's blocked by img-src CSP).
                        'common.bi.image':        '',
                        'common.bisize.width':    '0px',
                        'common.bisize.height':   '0px',
                        // Hide TUI's built-in Load / Download buttons — we have Cancel/Save.
                        'loadButton.display':     'none',
                        'downloadButton.display': 'none',
                        // Absolute paths so icon sprites resolve from any page URL.
                        'menu.normalIcon.path':      '/lib/tui-image-editor/svg/icon-d.svg',
                        'menu.normalIcon.name':      'icon-d',
                        'menu.activeIcon.path':      '/lib/tui-image-editor/svg/icon-b.svg',
                        'menu.activeIcon.name':      'icon-b',
                        'menu.disabledIcon.path':    '/lib/tui-image-editor/svg/icon-a.svg',
                        'menu.disabledIcon.name':    'icon-a',
                        'menu.hoverIcon.path':       '/lib/tui-image-editor/svg/icon-c.svg',
                        'menu.hoverIcon.name':       'icon-c',
                        'submenu.normalIcon.path':   '/lib/tui-image-editor/svg/icon-d.svg',
                        'submenu.normalIcon.name':   'icon-d',
                        'submenu.activeIcon.path':   '/lib/tui-image-editor/svg/icon-b.svg',
                        'submenu.activeIcon.name':   'icon-b',
                        // Higher-contrast icon colours on the dark background.
                        'menu.normalIcon.color':    '#bbbbbb',
                        'menu.activeIcon.color':    '#ffffff',
                        'menu.disabledIcon.color':  '#555555',
                        'menu.hoverIcon.color':     '#ffffff',
                        'submenu.normalIcon.color': '#bbbbbb',
                        'submenu.activeIcon.color': '#ffffff',
                    },
                },
                cssMaxWidth:      w,
                cssMaxHeight:     h,
                selectionStyle:   { cornerSize: 20, rotatingPointOffset: 70 },
                usageStatistics:  false,
            });
        } catch (e) {
            _modal.style.display = 'none';
            return { action: 'error', error: 'Editor init failed: ' + e.message };
        }

        const result = await new Promise(res => { _resolve = res; });
        _modal.style.display = 'none';
        return result;
    }

    globalThis.scImageEditor = {
        isImage(file) {
            if (file.type && file.type.startsWith('image/')) return true;
            return /\.(jpe?g|png|gif|webp|heic|heif)$/i.test(file.name || '');
        },

        // Admin gallery editing: load an uploaded image from a same-origin URL, edit, POST back.
        // The upload happens inside JS so C# never touches the blob.
        // Returns { success, cancelled, error } via JS interop.
        async editAdminImage(imageUrl, imageName, eventId, fileId) {
            try { ensureReady(); } catch (e) {
                return { success: false, cancelled: false, error: 'Image editor not available: ' + e.message };
            }
            ensureModal();

            // Fetch as blob → object URL to avoid any cross-origin canvas taint.
            let objectUrl = null;
            try {
                const resp = await fetch(imageUrl);
                if (resp.ok) objectUrl = URL.createObjectURL(await resp.blob());
            } catch { /* fall through to error */ }

            if (!objectUrl) {
                return { success: false, cancelled: false, error: 'Could not download image for editing.' };
            }

            setTimeout(() => URL.revokeObjectURL(objectUrl), 10000);

            const result = await openEditorForUrl(objectUrl, imageName);

            if (result.action === 'error') {
                if (_editor) { _editor.destroy(); _editor = null; }
                return { success: false, cancelled: false, error: result.error };
            }

            if (result.action === 'cancel') {
                if (_editor) { _editor.destroy(); _editor = null; }
                return { success: false, cancelled: true, error: null };
            }

            // 'done': export FIRST, destroy AFTER, then upload.
            try {
                const dataUrl = _editor.toDataURL({ format: 'jpeg', quality: 0.92 });
                if (_editor) { _editor.destroy(); _editor = null; }

                // fetch() cannot load data: URLs in Chrome — decode base64 directly.
                const blob = _dataUrlToBlob(dataUrl);
                const baseName  = (imageName || 'photo').replace(/\.[^/.]+$/, '');

                const form = new FormData();
                form.append('file', blob, baseName + '_edited.jpg');

                const uploadResp = await fetch(`/api/files/${fileId}/overwrite-edit`, {
                    method: 'POST',
                    body:   form,
                });

                if (uploadResp.ok) {
                    return { success: true, cancelled: false, error: null };
                }
                const msg = await uploadResp.text().catch(() => '');
                return { success: false, cancelled: false,
                    error: msg || `Upload failed (HTTP ${uploadResp.status})` };
            } catch (e) {
                if (_editor) { _editor.destroy(); _editor = null; }
                return { success: false, cancelled: false, error: e?.message || 'Export failed.' };
            }
        },

        // Used for future upload-page editor integration (not currently wired to uploads).
        async openForFile(originalFile) {
            ensureReady();
            ensureModal();

            let file = originalFile;
            if (globalThis.scUpload?.maybeConvertHeic) {
                file = await globalThis.scUpload.maybeConvertHeic(originalFile);
            }

            const objectUrl = URL.createObjectURL(file);
            setTimeout(() => URL.revokeObjectURL(objectUrl), 10000);

            const result = await openEditorForUrl(objectUrl, file.name || 'photo');

            if (result.action === 'error' || result.action === 'cancel') {
                if (_editor) { _editor.destroy(); _editor = null; }
                return { file: null, cancelled: result.action === 'cancel', edited: false };
            }

            // 'done': export FIRST, destroy AFTER.
            try {
                const dataUrl    = _editor.toDataURL({ format: 'jpeg', quality: 0.92 });
                if (_editor) { _editor.destroy(); _editor = null; }

                const blob       = _dataUrlToBlob(dataUrl);
                const baseName   = (file.name || 'photo').replace(/\.[^/.]+$/, '');
                const editedFile = new File([blob], `${baseName}.jpg`, { type: 'image/jpeg' });
                return { file: editedFile, cancelled: false, edited: true };
            } catch {
                if (_editor) { _editor.destroy(); _editor = null; }
                return { file: originalFile, cancelled: false, edited: false };
            }
        },
    };
})();
