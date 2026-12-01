from datetime import datetime
from pathlib import Path
import re
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[2]
folder = root / 'ASCII Hero' / 'ASCII Hero.Client' / 'wwwroot' / 'Assets' / 'Global'
expected_colors = dict(re.findall(r'^([0-9A-Z])\s*=\s*(#[0-9A-Fa-f]{6})', (folder / 'ColorPalette.ini').read_text(), re.M))
with sync_playwright() as p:
	browser = p.chromium.launch(channel='msedge', headless=True)
	page = browser.new_page(viewport={'width': 1500, 'height': 1100})
	errors = []
	page.on('pageerror', lambda error: errors.append(str(error)))
	branding = []
	library_controls = []
	for filename, title in [('SpriteLibrary.htm', 'Sprite Library'), ('ColorPalette.htm', 'Color Palette'),
		('SoundLibrary.htm', 'Sound Library'), ('InterfaceColors.htm', 'Interface Colors'),
		('MaterialLibrary.htm', 'Material Library')]:
		page.goto((folder / filename).as_uri())
		page.evaluate('document.fonts.ready')
		assert page.locator('h1').inner_text() == title
		assert page.locator('.brand').inner_text() == 'ASCII Hero'
		assert page.locator('.eyebrow').inner_text() == 'ASSET REFERENCE'
		reference_date = page.locator('header .reference-date').inner_text()
		assert re.fullmatch(r'Date: \d{1,2} [A-Za-z]+ \d{4}', reference_date), reference_date
		datetime.strptime(reference_date, 'Date: %d %B %Y')
		assert page.locator('header a').count() == 0
		assert page.evaluate('document.fonts.check("48px SpriteVGA")')
		style = page.locator('.brand').evaluate('e => { const s = getComputedStyle(e); return [s.fontFamily, s.fontSize, s.color, e.getBoundingClientRect().x]; }')
		assert style[:3] == ['SpriteVGA, monospace', '48px', 'rgb(0, 255, 0)'], style
		assert page.locator('header > p:not(.reference-date)').count() == 1
		assert page.locator('header > p:not(.reference-date)').inner_text().startswith('Browse ')
		assert page.locator('footer').count() == 0
		assert page.locator('header').evaluate('e => getComputedStyle(e).paddingBottom') == '8px'
		assert page.locator('main').evaluate('e => getComputedStyle(e).paddingTop') == '8px'
		text_styles = page.evaluate('''() => ['body', 'h1', '.eyebrow', '.reference-date'].map(selector => {
			const s = getComputedStyle(document.querySelector(selector));
			return [s.fontFamily, s.fontSize, s.color];
		})''')
		branding.append([style, text_styles])
		if filename == 'ColorPalette.htm':
			assert page.locator('.swatch-card').count() == len(expected_colors)
			colors = page.locator('.color-box').evaluate_all('nodes => nodes.map(e => [e.textContent, e.style.backgroundColor])')
			def rgb(hex_color):
				return 'rgb(' + ', '.join(str(int(hex_color[i:i + 2], 16)) for i in [1, 3, 5]) + ')'
			assert dict(colors) == {code: rgb(color) for code, color in expected_colors.items()}
			assert page.locator('header a').count() == 0
			for width, columns in [(1500, 4), (1200, 4), (900, 2), (390, 1)]:
				page.set_viewport_size({'width': width, 'height': 1100})
				assert page.locator('.palette-grid').evaluate('e => getComputedStyle(e).gridTemplateColumns.split(" ").length') == columns
				assert page.evaluate('document.documentElement.scrollWidth <= innerWidth')
			page.set_viewport_size({'width': 1500, 'height': 1100})
		if filename != 'ColorPalette.htm':
			page.wait_for_selector('html[data-ready="true"]')
		if filename not in ('SpriteLibrary.htm', 'MaterialLibrary.htm'):
			assert page.locator('#backdrop').count() == 0
			assert page.locator('#reference-backdrops').count() == 0
			if filename == 'ColorPalette.htm':
				assert page.locator('.desc-box').count() == len(expected_colors)
				assert all(value == 'rgb(26, 32, 40)' for value in page.locator('.swatch-card').evaluate_all('nodes => nodes.map(e => getComputedStyle(e).backgroundColor)'))
			if filename == 'InterfaceColors.htm':
				assert page.locator('#defaults').count() == 0
				assert 'Menu text, HUD and loading bars use' not in page.locator('main').inner_text()
		else:
			assert page.locator('#backdrop option').all_text_contents() == ['Black', 'Charcoal', 'Dark green (C)', 'Dark red (K)']
			assert page.locator('main #search').count() == 1
			library_controls.append(page.locator('#search, #zoom, #backdrop, #animate').evaluate_all('nodes => nodes.map(e => { const r = e.getBoundingClientRect(); return [r.x, r.y, r.width, r.height]; })'))
			body_color = page.locator('body').evaluate('e => getComputedStyle(e).backgroundColor')
			for code in ['0', '1', 'C', 'K']:
				color = expected_colors[code]
				page.locator('#backdrop').select_option(color)
				expected_rgb = 'rgb(' + ', '.join(str(int(color[i:i + 2], 16)) for i in [1, 3, 5]) + ')'
				assert page.locator('body').evaluate('e => getComputedStyle(e).backgroundColor') == body_color
				assert all(value == expected_rgb for value in page.locator('.stage').evaluate_all('nodes => nodes.map(e => getComputedStyle(e).backgroundColor)'))
		page.set_viewport_size({'width': 390, 'height': 844})
		assert page.evaluate('document.documentElement.scrollWidth <= innerWidth'), filename
		page.set_viewport_size({'width': 1500, 'height': 1100})
	assert all(style == branding[0] for style in branding), branding
	assert library_controls[0] == library_controls[1], library_controls
	assert not errors, errors
	print(f'PASS: identical green VGA branding, matching library controls, offline fonts, all {len(expected_colors)} exact palette colors and responsive layout on all five pages.')
	browser.close()
