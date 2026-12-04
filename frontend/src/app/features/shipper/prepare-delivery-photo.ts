const MAX_EDGE = 2400;
const MIN_EDGE = 960;
const MAX_UPLOAD_BYTES = 1024 * 1024;
const QUALITY = 0.82;

export async function prepareDeliveryPhoto(file: File, previewUrl: string): Promise<File> {
  const image = new Image();
  image.src = previewUrl;
  await image.decode();

  const canvas = document.createElement('canvas');
  const context = canvas.getContext('2d');
  if (!context) throw new Error('Canvas unavailable.');

  const longest = Math.max(image.naturalWidth, image.naturalHeight);
  const minimum = Math.min(MIN_EDGE, longest);
  let edge = Math.min(MAX_EDGE, longest);

  try {
    while (true) {
      canvas.width = Math.max(1, Math.round(image.naturalWidth * edge / longest));
      canvas.height = Math.max(1, Math.round(image.naturalHeight * edge / longest));
      context.imageSmoothingQuality = 'high';
      context.drawImage(image, 0, 0, canvas.width, canvas.height);

      let blob = await encode(canvas, 'image/webp');
      if (blob?.type !== 'image/webp') {
        context.globalCompositeOperation = 'destination-over';
        context.fillStyle = '#fff';
        context.fillRect(0, 0, canvas.width, canvas.height);
        blob = await encode(canvas, 'image/jpeg');
      }
      if (!blob || !['image/webp', 'image/jpeg'].includes(blob.type) || blob.size === 0) {
        throw new Error('Photo encoding failed.');
      }
      if (blob.size <= MAX_UPLOAD_BYTES) {
        const extension = blob.type === 'image/webp' ? 'webp' : 'jpg';
        return new File([blob], file.name.replace(/\.[^.]+$/, `.${extension}`), { type: blob.type });
      }
      if (edge <= minimum) throw new Error('Photo exceeds the upload target.');
      edge = Math.max(minimum, Math.floor(edge * 0.75));
    }
  } finally {
    canvas.width = canvas.height = 0;
  }
}

function encode(canvas: HTMLCanvasElement, type: string): Promise<Blob | null> {
  return new Promise(resolve => canvas.toBlob(resolve, type, QUALITY));
}
