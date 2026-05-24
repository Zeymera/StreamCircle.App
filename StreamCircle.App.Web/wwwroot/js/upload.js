// Direct-to-R2 upload helper. File bytes never touch the Blazor/SignalR pipeline:
// browser → presign (API) → PUT (R2) → confirm (API).
//
// Blazor pages call window.scUpload.initGuestUploader(opts) once after first render,
// passing a DotNetObjectReference for state callbacks and the inputs to watch.

window.scUpload = window.scUpload || {};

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

// Process a single File from a native <input type="file">: presign → PUT → confirm.
// dotnetRef is a DotNetObjectReference exposing OnFileQueued / OnFileDone / OnFileError.
async function processFile(eventId, file, dotnetRef) {
    // tempId is the browser-side handle Blazor uses to update queue UI before we
    // know the server-side fileId.
    const tempId = (crypto && crypto.randomUUID) ? crypto.randomUUID() : String(Date.now() + Math.random());

    await dotnetRef.invokeMethodAsync('OnFileQueued', tempId, file.name || 'file');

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
        const presign = await presignResp.json();   // { fileId, uploadUrl, storedExtension }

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
    } catch (e) {
        await dotnetRef.invokeMethodAsync('OnFileError', tempId, e?.message || String(e));
    }
}

// Wire up one or more native <input type="file"> elements to the upload flow.
// opts = { dotnetRef, eventId, inputIds: string[], maxFiles?: number }
window.scUpload.initGuestUploader = function (opts) {
    const max = opts.maxFiles || 50;
    let inFlight = 0;

    const onChange = (e) => {
        const files = Array.from(e.target.files || []).slice(0, max);
        // Process in parallel — server semaphore already limits concurrency at the API.
        // Mobile browsers don't actually parallelise much over a single connection.
        files.forEach(async (f) => {
            inFlight++;
            try { await processFile(opts.eventId, f, opts.dotnetRef); }
            finally { inFlight--; }
        });
        // Allow re-selecting the same file later.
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
