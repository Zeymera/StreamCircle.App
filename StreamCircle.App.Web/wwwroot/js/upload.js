// Direct-to-R2 upload helper. File bytes never touch the Blazor/SignalR pipeline:
// browser → presign (API) → PUT (R2) → confirm (API).
//
// Blazor pages call window.scUpload.initGuestUploader(opts) once after first render,
// passing a DotNetObjectReference for state callbacks and the inputs to watch.

globalThis.scUpload = globalThis.scUpload || {};

// Lazily load heic2any and convert HEIC/HEIF → JPEG before upload.
// On iOS/Safari the browser already converts HEIC to JPEG automatically;
// this handles desktop Chrome/Firefox where the original .heic is sent.
async function maybeConvertHeic(file) {
    const isHeic = file.type === 'image/heic' || file.type === 'image/heif' ||
                   /\.(heic|heif)$/i.test(file.name || '');
    if (!isHeic) return file;

    try {
        if (!globalThis.heic2any) {
            await new Promise((resolve, reject) => {
                const s = document.createElement('script');
                s.src = 'https://cdn.jsdelivr.net/npm/heic2any@0.0.4/dist/heic2any.js';
                s.onload = resolve;
                s.onerror = reject;
                document.head.appendChild(s);
            });
        }
        const jpeg = await globalThis.heic2any({ blob: file, toType: 'image/jpeg', quality: 0.85 });
        const jpegName = (file.name || 'photo').replace(/\.(heic|heif)$/i, '.jpg');
        return new File([jpeg], jpegName, { type: 'image/jpeg' });
    } catch {
        return file; // fallback: keep original and let server handle it
    }
}

// Internal: PUT a blob to a presigned URL with retry + backoff.
function putWithRetry(url, blob, contentType, opts) {
    opts = opts || {};
    const maxAttempts = opts.maxAttempts || 3;
    const timeoutMs   = opts.timeoutMs   || 15 * 60 * 1000;

    return (async () => {
        let last = null;
        for (let attempt = 1; attempt <= maxAttempts; attempt++) {
            try {
                const r = await putOnce(url, blob, contentType, timeoutMs);
                if (r.ok) return r;
                // 4xx is a hard failure (bad signature, file too large at R2, etc.)
                if (r.status >= 400 && r.status < 500) return r;
                last = r;
            } catch (e) {
                last = { ok: false, status: 0, message: e?.message || String(e) };
            }
            if (attempt < maxAttempts) {
                const delay = Math.min(1000 * Math.pow(2, attempt - 1), 8000);
                await new Promise(r => setTimeout(r, delay));
            }
        }
        return last || { ok: false, status: 0, message: 'upload failed' };
    })();
}

function putOnce(url, blob, contentType, timeoutMs) {
    return new Promise((resolve) => {
        const xhr = new XMLHttpRequest();
        xhr.open('PUT', url, true);
        if (contentType) xhr.setRequestHeader('Content-Type', contentType);
        xhr.timeout = timeoutMs;
        xhr.onload = () => xhr.status >= 200 && xhr.status < 300
            ? resolve({ ok: true })
            : resolve({ ok: false, status: xhr.status, message: xhr.responseText || `HTTP ${xhr.status}` });
        xhr.onerror   = () => resolve({ ok: false, status: 0, message: 'network error' });
        xhr.ontimeout = () => resolve({ ok: false, status: 0, message: 'timeout' });
        xhr.onabort   = () => resolve({ ok: false, status: 0, message: 'aborted' });
        xhr.send(blob);
    });
}

// Module-level state so Retry can re-run the flow without asking the user to
// pick the file again. Keyed by tempId → { file, eventId, dotnetRef, isEdited? }.
const _inFlight = new Map();

// Process a single File from a native <input type="file">: presign → PUT → confirm.
// dotnetRef is a DotNetObjectReference exposing OnFileQueued / OnFileDone / OnFileError.
async function processFile(eventId, file, dotnetRef, existingTempId) {
    const tempId = existingTempId
        || crypto?.randomUUID?.() || String(Date.now() + Math.random());

    // Notify Blazor immediately so the UI row appears before HEIC conversion starts.
    // Conversion can take several seconds; without this the screen looks frozen.
    if (!existingTempId) {
        await dotnetRef.invokeMethodAsync('OnFileQueued', tempId, file.name || 'file');
        // Convert HEIC/HEIF → JPEG so thumbnails and previews work in all browsers.
        // On iOS/Safari the browser converts automatically; this handles desktop Chrome/Firefox.
        file = await maybeConvertHeic(file);
    }

    // Store the converted file so Retry re-uploads the JPEG, not the original HEIC.
    _inFlight.set(tempId, { file, eventId, dotnetRef });

    const contentType = file.type && file.type.length > 0 ? file.type : 'application/octet-stream';

    try {
        // 1) Presign
        const presignResp = await fetch(`/api/events/${eventId}/guest-presign`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ fileName: file.name, contentType: contentType, fileSizeBytes: file.size }),
        });
        if (!presignResp.ok) {
            const text = await presignResp.text();
            await dotnetRef.invokeMethodAsync('OnFileError', tempId, text || `presign HTTP ${presignResp.status}`);
            return;
        }
        const presign = (await presignResp.json()).data;   // data { fileId, uploadUrl, storedExtension }

        // 2) PUT directly to R2
        const put = await putWithRetry(presign.uploadUrl, file, contentType);
        if (!put.ok) {
            await dotnetRef.invokeMethodAsync('OnFileError', tempId, put.message || 'upload failed');
            return;
        }

        // 3) Confirm
        const confirmResp = await fetch(`/api/events/${eventId}/guest-confirm/${presign.fileId}`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                fileName:        file.name,
                contentType:     contentType,
                fileSizeBytes:   file.size,
                storedExtension: presign.storedExtension,
            }),
        });
        if (!confirmResp.ok) {
            const text = await confirmResp.text();
            await dotnetRef.invokeMethodAsync('OnFileError', tempId, text || `confirm HTTP ${confirmResp.status}`);
            return;
        }

        await dotnetRef.invokeMethodAsync('OnFileDone', tempId);
        _inFlight.delete(tempId);   // success — drop the stored reference
    } catch (e) {
        await dotnetRef.invokeMethodAsync('OnFileError', tempId, e?.message || String(e));
        // Keep _inFlight entry — Retry needs it.
    }
}

// Sends an already-edited image blob through the server-side processing endpoint
// (SkiaSharp normalisation → R2) instead of the direct presign → PUT flow.
async function processEditedFile(eventId, file, dotnetRef, existingTempId) {
    const tempId = existingTempId
        || crypto?.randomUUID?.() || String(Date.now() + Math.random());

    if (!existingTempId) {
        await dotnetRef.invokeMethodAsync('OnFileQueued', tempId, file.name || 'file');
    }

    _inFlight.set(tempId, { file, eventId, dotnetRef, isEdited: true });

    try {
        let resp = null;
        for (let attempt = 1; attempt <= 3; attempt++) {
            try {
                const body = new FormData();
                body.append('file', file, file.name);
                resp = await fetch(`/api/events/${eventId}/guest-upload-edited`, {
                    method: 'POST',
                    body,
                });
                if (resp.ok) break;
                if (resp.status >= 400 && resp.status < 500) break; // don't retry 4xx
            } catch (e) {
                resp = null;
                if (attempt < 3) {
                    await new Promise(r => setTimeout(r, Math.min(1000 * Math.pow(2, attempt - 1), 8000)));
                }
            }
        }

        if (!resp?.ok) {
            const msg = resp ? await resp.text() : 'network error';
            await dotnetRef.invokeMethodAsync('OnFileError', tempId, msg || `HTTP ${resp?.status}`);
            return;
        }

        await dotnetRef.invokeMethodAsync('OnFileDone', tempId);
        _inFlight.delete(tempId);
    } catch (e) {
        await dotnetRef.invokeMethodAsync('OnFileError', tempId, e?.message || String(e));
    }
}

// Called from Blazor when the user taps the Retry button next to a failed row.
globalThis.scUpload.retry = function (tempId) {
    const entry = _inFlight.get(tempId);
    if (!entry) return;
    if (entry.isEdited) {
        processEditedFile(entry.eventId, entry.file, entry.dotnetRef, tempId);
    } else {
        processFile(entry.eventId, entry.file, entry.dotnetRef, tempId);
    }
};

// Exported so imageEditor.js can call it for HEIC → JPEG conversion before editing.
globalThis.scUpload.maybeConvertHeic = maybeConvertHeic;

// Slideshow helpers — fullscreen toggle is the only piece that needs JS.
globalThis.scSlideshow = globalThis.scSlideshow || {};
globalThis.scSlideshow.toggleFullscreen = function () {
    if (document.fullscreenElement) {
        if (document.exitFullscreen) document.exitFullscreen();
        if (document.webkitExitFullscreen) document.webkitExitFullscreen();
    } else {
        let el = document.documentElement;
        if (el.requestFullscreen) el.requestFullscreen();
        if (el.webkitRequestFullscreen) el.webkitRequestFullscreen();
    }
};

// Wire up one or more native <input type="file"> elements to the upload flow.
// opts = { dotnetRef, eventId, inputIds: string[], maxFiles?: number }
globalThis.scUpload.initGuestUploader = function (opts) {
    const max = opts.maxFiles || 50;
    let inFlight = 0;

    const onChange = (e) => {
        const files = Array.from(e.target.files || []).slice(0, max);
        files.forEach(async (f) => {
            inFlight++;
            try { await processFile(opts.eventId, f, opts.dotnetRef); }
            finally { inFlight--; }
        });
        e.target.value = '';
    };

    (opts.inputIds || []).forEach((id) => {
        const el = document.getElementById(id);
        if (el && !el.dataset.scWired) {
            el.addEventListener('change', onChange);
            el.dataset.scWired = '1';
        }
    });
};
