from configparser import ConfigParser
from datetime import date
from pathlib import Path
import base64
import json
import re

ROOT = Path(__file__).resolve().parents[2]
GLOBAL = ROOT / 'ASCII Hero' / 'ASCII Hero.Client' / 'wwwroot' / 'Assets' / 'Global'


def read_ini(filename):
	parser = ConfigParser(interpolation=None, inline_comment_prefixes=(';',))
	parser.optionxform = str
	parser.read_string((GLOBAL / filename).read_text(encoding='utf-8-sig'))
	return {name: dict(parser[name]) for name in parser.sections()}


def read_frames(path):
	if not path.exists():
		return []
	blocks = []
	current = []
	for line in path.read_text(encoding='utf-8-sig').rstrip('\n').split('\n'):
		if line.strip() in {'//end', '//end frame'}:
			if current:
				blocks.append(current)
				current = []
		else:
			current.append(line)
	if current:
		blocks.append(current)
	return blocks


def date_label():
	today = date.today()
	return f'{today.day} {today.strftime("%B %Y")}'


def font_face():
	font = base64.b64encode((GLOBAL.parents[1] / 'fonts' / 'WebPlus_IBM_VGA_8x16.woff').read_bytes()).decode('ascii')
	return f'@font-face {{ font-family: SpriteVGA; src: url(data:font/woff;base64,{font}) format("woff"); font-display: block; }}'


def embed_json(data):
	return json.dumps(data, ensure_ascii=True, separators=(',', ':'), allow_nan=False).replace('<', '\\u003c')


def apply_backdrops(html):
	palette = read_ini('ColorPalette.ini')['Colors']
	choices = [('Black', palette['0']), ('Charcoal', palette['1']),
		('Dark green (C)', palette['C']), ('Dark red (K)', palette['K'])]
	script = Path(__file__).with_name('reference-backdrops.js').read_text(encoding='utf-8')
	script = script.replace('__BACKDROPS__', embed_json(choices))
	html = re.sub(r'\s*<script id="reference-backdrops">.*?</script>', '', html, flags=re.S)
	return html.replace('</body>', '<script id="reference-backdrops">' + script + '</script>\n</body>')


def apply_font(html):
	html, count = re.subn(r'@font-face\s*\{[^}]+\}', lambda match: font_face(), html)
	if count != 1:
		raise ValueError('Expected exactly one VGA font-face declaration.')
	return re.sub(r'\s*<script id="reference-backdrops">.*?</script>', '', html, flags=re.S)


def write_page(template_name, output_name, data, **replacements):
	html = Path(__file__).with_name(template_name).read_text(encoding='utf-8')
	css = Path(__file__).with_name('reference-page.css').read_text(encoding='utf-8')
	html = html.replace('__COMMON_CSS__', font_face() + '\n' + css)
	html = html.replace('__DATE__', date_label()).replace('__DATA__', embed_json(data))
	for key, value in replacements.items():
		if key not in html:
			raise ValueError(f'Missing template placeholder: {key}')
		html = html.replace(key, value)
	if re.search(r'__[A-Z_]+__', html):
		raise ValueError(f'Unresolved template placeholder in {template_name}')
	output = GLOBAL / output_name
	output.write_text(apply_backdrops(html) if output_name == 'MaterialLibrary.htm' else html, encoding='utf-8')
	print(f'Generated {output}')
