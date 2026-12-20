// Photo uploads that survive iOS pausing the page.
// Opening the camera or photo library on an iPhone suspends the page and drops Blazor's live
// connection, so photos are shrunk in the browser and sent with a normal HTTP request instead.
// The result is handed to the page once its connection is back.
(function () {
    const MAX_SIDE = 1200;

    function shrink(file) {
        return new Promise((resolve, reject) => {
            const url = URL.createObjectURL(file);
            const img = new Image();
            img.onload = () => {
                URL.revokeObjectURL(url);
                const scale = Math.min(1, MAX_SIDE / Math.max(img.naturalWidth, img.naturalHeight));
                const canvas = document.createElement('canvas');
                canvas.width = Math.max(1, Math.round(img.naturalWidth * scale));
                canvas.height = Math.max(1, Math.round(img.naturalHeight * scale));
                canvas.getContext('2d').drawImage(img, 0, 0, canvas.width, canvas.height);
                canvas.toBlob(b => b ? resolve(b) : reject(new Error('Could not process the photo.')), 'image/jpeg', 0.85);
            };
            img.onerror = () => { URL.revokeObjectURL(url); reject(new Error('This browser can\'t read that image type.')); };
            img.src = url;
        });
    }

    // Call into .NET, retrying while the Blazor connection reconnects (e.g. after the camera closes).
    async function notify(ref, method, ...args) {
        for (let i = 0; i < 120; i++) {
            try { return await ref.invokeMethodAsync(method, ...args); }
            catch { await new Promise(r => setTimeout(r, 500)); }
        }
    }

    window.inventoryPhoto = {
        attach(input, dotnet) {
            if (!input) return;
            input._inventoryRef = dotnet; // latest component wins
            if (input._inventoryAttached) return;
            input._inventoryAttached = true;
            input.addEventListener('change', async () => {
                const file = input.files && input.files[0];
                input.value = ''; // lets the same photo be picked again
                if (!file) return;
                const ref = input._inventoryRef;
                notify(ref, 'PhotoUploading');
                try {
                    let body;
                    try { body = await shrink(file); } catch { body = file; } // server checks the type
                    const res = await fetch('photos/upload', {
                        method: 'POST',
                        body,
                        credentials: 'same-origin',
                        headers: { 'Content-Type': body.type || 'application/octet-stream', 'X-Requested-With': 'inventory' },
                    });
                    if (!res.ok) throw new Error((await res.text()) || `Upload failed (${res.status}).`);
                    const { name } = await res.json();
                    await notify(ref, 'PhotoUploaded', name);
                } catch (e) {
                    await notify(ref, 'PhotoFailed', e && e.message ? e.message : String(e));
                }
            });
        },
    };
})();
