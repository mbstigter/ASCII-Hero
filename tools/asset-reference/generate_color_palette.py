from html import escape
import re

from reference_page import GLOBAL, apply_font, date_label

output = GLOBAL / 'ColorPalette.htm'
html = output.read_text(encoding='utf-8')
colors = []
in_colors = False
for line in (GLOBAL / 'ColorPalette.ini').read_text(encoding='utf-8-sig').splitlines():
	entry, _, description = line.partition(';')
	entry = entry.strip()
	if entry.startswith('[') and entry.endswith(']'):
		in_colors = entry.lower() == '[colors]'
	elif in_colors and entry:
		match = re.fullmatch(r'([0-9A-Z])\s*=\s*(#[0-9A-Fa-f]{6})', entry)
		if not match:
			raise ValueError(f'Invalid palette entry: {line}')
		code, color = match.groups()
		if any(existing[0] == code for existing in colors):
			raise ValueError(f'Duplicate palette code: {code}')
		colors.append((code, color.upper(), description.strip() or code))
if not colors:
	raise ValueError('No colors found in ColorPalette.ini [Colors].')

existing_text_colors = {
	(code, back.upper()): fore.upper()
	for back, fore, code in re.findall(
		r'class="color-box" style="background-color: (#[0-9A-Fa-f]{6}); color: (#[0-9A-Fa-f]{6});">([0-9A-Z])</div>', html)
}
cards = []
for code, color, description in colors:
	channels = [int(color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
	linear = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in channels]
	luminance = sum(c * weight for c, weight in zip(linear, (0.2126, 0.7152, 0.0722)))
	foreground = existing_text_colors.get((code, color), '#000000' if luminance > 0.179 else '#FFFFFF')
	cards.append(
		'        <div class="swatch-card">\n'
		f'            <div class="color-box" style="background-color: {color}; color: {foreground};">{code}</div>\n'
		f'            <div class="desc-box">{escape(description)}</div>\n'
		'        </div>')
pattern = r'(<main class="palette-grid"[^>]*>).*?(    </main>)'
updated, count = re.subn(pattern, lambda m: m[1] + '\n' + '\n'.join(cards) + '\n' + m[2], html, flags=re.S)
if count != 1:
	raise ValueError('Expected exactly one palette-grid main element in ColorPalette.htm.')
updated, count = re.subn(r'<p class="reference-date">.*?</p>', lambda m: f'<p class="reference-date">Date: {date_label()}</p>', updated)
if count != 1:
	raise ValueError('Expected exactly one reference-date paragraph in ColorPalette.htm.')
output.write_text(apply_font(updated), encoding='utf-8')
print(f'Updated {output}: {len(colors)} colors from ColorPalette.ini')
