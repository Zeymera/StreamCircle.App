'use strict';
// Client-side video thumbnail extraction.
// Finds every [data-sc-video-thumb] element that hasn't been processed yet,
// loads the video URL, seeks to the first few seconds, and draws the frame to a canvas.
// The element must contain a child <img data-sc-thumb-target> (hidden by default)
// and optionally a <div data-sc-thumb-placeholder> (the fallback icon).

globalThis.scVideoThumb = {
    generate: function () {
        const items = document.querySelectorAll('[data-sc-video-thumb]:not([data-sc-thumb-done])');
        items.forEach(function (container) {
            const url = container.getAttribute('data-sc-video-thumb');
            if (!url) return;
            container.setAttribute('data-sc-thumb-done', '1');

            const img         = container.querySelector('[data-sc-thumb-target]');
            const placeholder = container.querySelector('[data-sc-thumb-placeholder]');

            captureVideoFrame(url).then(function (dataUrl) {
                if (!dataUrl || !img) return;
                img.src = dataUrl;
                img.classList.remove('hidden');
                if (placeholder) placeholder.classList.add('hidden');
            });
        });
    }
};

function captureVideoFrame(url) {
    return new Promise(function (resolve) {
        var video   = document.createElement('video');
        var done    = false;
        var timer   = null;

        video.muted    = true;
        video.preload  = 'metadata';
        video.style.cssText = 'position:absolute;visibility:hidden;pointer-events:none;width:1px;height:1px;';
        document.body.appendChild(video);

        function finish(result) {
            if (done) return;
            done = true;
            clearTimeout(timer);
            video.pause();
            video.removeAttribute('src');
            video.load();
            document.body.removeChild(video);
            resolve(result);
        }

        video.onloadedmetadata = function () {
            video.currentTime = Math.min(1.5, video.duration * 0.1 || 0);
        };

        video.onseeked = function () {
            try {
                var maxW   = 640;
                var ratio  = Math.min(maxW / video.videoWidth, 1);
                var w      = Math.round(video.videoWidth  * ratio);
                var h      = Math.round(video.videoHeight * ratio);
                var canvas = document.createElement('canvas');
                canvas.width  = w || 320;
                canvas.height = h || 180;
                canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
                finish(canvas.toDataURL('image/jpeg', 0.75));
            } catch (e) {
                finish(null);
            }
        };

        video.onerror = function () { finish(null); };

        // Abort if video doesn't cooperate within 10 seconds.
        timer = setTimeout(function () { finish(null); }, 10000);

        video.src = url;
    });
}
