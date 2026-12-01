import base64
from pathlib import Path
import struct

from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[2]
wwwroot = root / 'ASCII Hero' / 'ASCII Hero.Client' / 'wwwroot'
svg = (wwwroot / 'favicon.svg').read_text(encoding='utf-8')
sizes = [16, 32, 48, 64, 128, 256, 512]

with sync_playwright() as playwright:
	browser = playwright.chromium.launch(channel='msedge', headless=True)
	page = browser.new_page()
	page.set_content('<!doctype html><html></html>')
	images = page.evaluate('''async ({svg, sizes}) => {
		const image = new Image();
		image.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
		await image.decode();
		return sizes.map(size => {
			const canvas = document.createElement('canvas');
			canvas.width = canvas.height = size;
			canvas.getContext('2d').drawImage(image, 0, 0, size, size);
			return canvas.toDataURL('image/png').split(',')[1];
		});
	}''', {'svg': svg, 'sizes': sizes})
	browser.close()

images = [base64.b64decode(image, validate=True) for image in images]
offset = 6 + 16 * (len(sizes) - 1)
entries = []
for size, image in zip(sizes[:-1], images[:-1], strict=True):
	dimension = 0 if size == 256 else size
	entries.append(struct.pack('<BBBBHHII', dimension, dimension, 0, 0, 1, 32, len(image), offset))
	offset += len(image)
(wwwroot / 'favicon.ico').write_bytes(struct.pack('<HHH', 0, 1, len(entries)) + b''.join(entries) + b''.join(images[:-1]))
(wwwroot / 'favicon-512.png').write_bytes(images[-1])
print('Generated transparent 16–256px favicon.ico and 512px favicon-512.png from favicon.svg')
