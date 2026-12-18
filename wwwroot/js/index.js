(() => {
    const form = document.getElementById('analyzeForm');
    const button = document.getElementById('analyzeButton');
    const input = document.getElementById('analysisInput');
    const imageInput = document.getElementById('MealImage');
    const imagePanel = document.getElementById('imagePreviewPanel');
    const imagePreview = document.getElementById('imagePreview');
    const imageStatus = document.getElementById('imageStatus');
    const removeImage = document.getElementById('removeImage');
    const overlay = document.getElementById('analysisOverlay');
    const message = document.getElementById('analysisMessage');
    const characterCount = document.getElementById('characterCount');
    if (!form || !button || !input || !imageInput || !imagePanel || !imagePreview || !imageStatus || !removeImage || !overlay || !message || !characterCount) return;

    const maxSourceFileBytes = 20 * 1024 * 1024;
    const maxUploadFileBytes = 5 * 1024 * 1024;
    const maxPixels = 60_000_000;
    const maxEdge = 1600;
    const aiAvailable = button.dataset.aiAvailable === 'true';
    let submitting = false;
    let imageProcessing = false;
    let imagePrepared = false;

    const updateButton = () => {
        button.disabled = !aiAvailable || submitting || imageProcessing;
        button.setAttribute('aria-disabled', button.disabled ? 'true' : 'false');
    };
    const updateCount = () => characterCount.textContent = `${input.value.length} / 100`;
    const clearImage = () => {
        imagePrepared = false;
        imageInput.value = '';
        imagePreview.removeAttribute('src');
        imagePanel.hidden = true;
        imageStatus.textContent = '';
        imageStatus.classList.remove('text-danger');
        imageInput.setCustomValidity('');
    };
    const setImageError = error => {
        imagePrepared = false;
        imageInput.value = '';
        imagePreview.removeAttribute('src');
        imagePanel.hidden = false;
        imageStatus.textContent = error;
        imageStatus.classList.add('text-danger');
        imageInput.setCustomValidity(error);
    };
    const loadImage = file => new Promise((resolve, reject) => {
        const reader = new FileReader();
        const image = new Image();
        image.onload = () => resolve(image);
        image.onerror = () => reject(new Error('画像を読み込めませんでした。'));
        reader.onload = () => { image.src = reader.result; };
        reader.onerror = () => reject(new Error('画像を読み込めませんでした。'));
        reader.readAsDataURL(file);
    });
    const canvasToBlob = canvas => new Promise((resolve, reject) => {
        canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error('画像を変換できませんでした。')), 'image/jpeg', 0.85);
    });

    input.addEventListener('input', () => {
        input.setCustomValidity('');
        updateCount();
    });
    updateCount();

    imageInput.addEventListener('change', async () => {
        imagePrepared = false;
        input.setCustomValidity('');
        imageInput.setCustomValidity('');
        imageStatus.classList.remove('text-danger');
        const file = imageInput.files?.[0];
        if (!file) { clearImage(); return; }
        const looksLikeImage = file.type.startsWith('image/') || /\.(heic|heif|jpe?g|png|webp)$/i.test(file.name);
        if (!looksLikeImage) { setImageError('料理の画像ファイルを選択してください。'); return; }
        if (file.size > maxSourceFileBytes) { setImageError('元の画像は20MB以下にしてください。'); return; }

        imageProcessing = true;
        imageStatus.textContent = '写真を準備しています...';
        imagePanel.hidden = false;
        updateButton();
        try {
            const source = await loadImage(file);
            if (source.naturalWidth * source.naturalHeight > maxPixels)
                throw new Error('画像の解像度が大きすぎます。別の写真を選択してください。');

            const scale = Math.min(1, maxEdge / Math.max(source.naturalWidth, source.naturalHeight));
            const width = Math.max(1, Math.round(source.naturalWidth * scale));
            const height = Math.max(1, Math.round(source.naturalHeight * scale));
            const canvas = document.createElement('canvas');
            canvas.width = width;
            canvas.height = height;
            const context = canvas.getContext('2d', { alpha: false });
            if (!context) throw new Error('画像を処理できませんでした。');
            context.fillStyle = '#ffffff';
            context.fillRect(0, 0, width, height);
            context.drawImage(source, 0, 0, width, height);
            const blob = await canvasToBlob(canvas);
            if (blob.size > maxUploadFileBytes) throw new Error('変換後の画像が5MBを超えました。別の写真を選択してください。');

            const converted = new File([blob], 'meal-photo.jpg', { type: 'image/jpeg', lastModified: Date.now() });
            const transfer = new DataTransfer();
            transfer.items.add(converted);
            imageInput.files = transfer.files;
            imagePreview.src = canvas.toDataURL('image/jpeg', 0.75);
            imageStatus.textContent = `${width} × ${height}px・${Math.max(1, Math.round(converted.size / 1024))}KB`;
            imagePrepared = true;
        } catch (error) {
            setImageError(error instanceof Error ? error.message : '画像を処理できませんでした。');
        } finally {
            imageProcessing = false;
            updateButton();
        }
    });

    removeImage.addEventListener('click', clearImage);

    form.addEventListener('submit', event => {
        if (imageProcessing) { event.preventDefault(); return; }
        if (!input.value.trim() && !imagePrepared) {
            event.preventDefault();
            input.setCustomValidity('食事・運動の内容を入力するか、料理の写真を選択してください。');
            input.reportValidity();
            return;
        }
        if (!form.checkValidity()) return;
        if (submitting) { event.preventDefault(); return; }
        submitting = true;
        updateButton();
        input.readOnly = true;
        input.setAttribute('aria-busy', 'true');
        imageInput.setAttribute('aria-busy', 'true');
        overlay.hidden = false;
        message.textContent = imageInput.files?.length ? '料理の写真を大体計算しています' : '食事・運動を大体計算しています';
        document.body.classList.add('analysis-pending');
        window.setTimeout(() => { message.textContent = 'まだ大体計算中です... もう少しお待ちください'; }, 5000);
    });

    updateButton();
})();
