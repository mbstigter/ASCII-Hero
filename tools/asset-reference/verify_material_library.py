import base64
import json
import re
from playwright.sync_api import sync_playwright
from reference_page import GLOBAL, read_frames, read_ini


source = read_ini('MaterialLibrary.ini')
for name in ['Rope', 'Chainsaw', 'Laser', 'Human', 'Pack', 'Conveyor', 'Snake', 'Bird', 'Fish', 'Insect', 'Plant']:
	assert 'ForegroundColor' not in source[name], name
assert source['Crate']['ForegroundColor'] == 'B'
palette = read_ini('ColorPalette.ini')['Colors']
interface = read_ini('InterfaceColors.ini')
theme = interface['Defaults']['Foreground']
fallback = interface[theme][theme + 'Normal']
with sync_playwright() as p:
	browser = p.chromium.launch(channel='msedge', headless=True)
	page = browser.new_page(viewport={'width': 1500, 'height': 1100})
	errors = []
	page.on('pageerror', lambda error: errors.append(str(error)))
	page.route('http://**/*', lambda route: route.abort())
	page.route('https://**/*', lambda route: route.abort())
	page.goto((GLOBAL / 'MaterialLibrary.htm').as_uri())
	page.wait_for_selector('html[data-ready="true"]')
	assert page.locator('#error').is_hidden()
	data = json.loads(page.locator('#material-data').text_content())
	assert [row['name'] for row in data] == list(source)
	assert page.locator('.material-row').count() == len(source)
	assert page.locator('#summary').inner_text() == f'{len(source)} materials'
	font = re.search(r'data:font/woff;base64,([^)]*)', (GLOBAL / 'MaterialLibrary.htm').read_text(encoding='utf-8')).group(1)
	assert base64.b64decode(font) == (GLOBAL.parents[1] / 'fonts' / 'WebPlus_IBM_VGA_8x16.woff').read_bytes()
	for row in data:
		properties = source[row['name']]
		assert row['properties'] == properties
		assert len(row['variants']) == (2 if 'Character' in properties else 0)
		for variant in row['variants']:
			horizontal = variant['name'] == 'Horizontal'
			water = row['name'] == 'Water'
			assert (variant['width'], variant['height']) == ((12, 2 if water else 1) if horizontal else (2, 6))
			if water:
				clip = 'still' if horizontal else 'vertical_down'
				assert variant['clip'] == clip
				folder = GLOBAL / 'Sprites' / 'WaterSurface'
				layers = [read_frames(folder / f'WaterSurface_{clip}_{layer}.txt') for layer in ['characters', 'foregroundcolors', 'backgroundcolors']]
				assert len(variant['frames']) == len(layers[0])
				settings = read_ini(r'Sprites\WaterSurface\WaterSurface_settings.ini')
				assert variant['seconds'] == float(settings.get('Animation.' + clip, settings['Animation'])['FrameDurationSeconds'])
			else:
				assert len(variant['frames']) == 1
			for index, cells in enumerate(variant['frames']):
				assert len(cells) == variant['width'] * variant['height']
				for x, y, glyph, fore, back in cells:
					interior = water and (y > 0 if horizontal else x > 0)
					if water and not interior:
						sy = y % len(layers[0][index])
						sx = x % len(layers[0][index][sy])
						assert [glyph, fore, back] == [layers[0][index][sy][sx], palette[layers[1][index][sy][sx]], palette[layers[2][index][sy][sx]]]
					else:
						assert glyph == (' ' if interior else properties['Character'].strip('\"\''))
						assert fore == palette.get(properties.get('ForegroundColor'), fallback)
						code = properties.get('BackgroundColor')
						assert back == (None if not code or code == 'None' else palette[code])
			canvas = page.get_by_role('img', name=row['name'] + ' / ' + variant['name'], exact=True)
			assert canvas.evaluate('(c) => [c.width, c.height]') == [variant['width'] * 8, variant['height'] * 16]
			visible = canvas.evaluate("c => c.getContext('2d').getImageData(0, 0, c.width, c.height).data.some((v, i) => i % 4 === 3 && v > 0)")
			assert visible == any(cell[2].strip() or cell[4] for cell in variant['frames'][0])
			if water:
				pixels = canvas.evaluate('''c => {
					const context = c.getContext('2d');
					return Array.from(context.getImageData(0, 0, c.width, c.height).data);
				}''')
				blue = [int(palette['H'][i:i + 2], 16) for i in (1, 3, 5)] + [255]
				for y in range(variant['height'] * 16):
					for x in range(variant['width'] * 8):
						if (y >= 16 if horizontal else x >= 8):
							offset = (y * variant['width'] * 8 + x) * 4
							assert pixels[offset:offset + 4] == blue
	page.locator('#search').fill('water')
	assert page.locator('.material-row:visible h2').all_text_contents() == ['Water']
	water_canvas = page.get_by_role('img', name='Water / Vertical', exact=True)
	water_canvas.scroll_into_view_if_needed()
	before = water_canvas.evaluate('c => c.toDataURL()')
	assert water_canvas.get_attribute('data-frame') == '0'
	page.locator('#animate').check()
	page.wait_for_function("document.querySelector('[aria-label=\"Water / Vertical\"]').dataset.frame !== '0'")
	assert water_canvas.evaluate('c => c.toDataURL()') != before
	page.locator('#animate').uncheck()
	paused = water_canvas.get_attribute('data-frame')
	page.wait_for_timeout(350)
	assert water_canvas.get_attribute('data-frame') == paused
	page.emulate_media(reduced_motion='reduce')
	assert not page.locator('#animate').is_checked()
	page.locator('#zoom').select_option('2')
	assert page.locator('canvas:visible').first.evaluate('c => parseInt(c.style.width) === c.width * 2')
	page.locator('#backdrop').select_option(palette['C'])
	assert page.locator('.stage:visible').first.evaluate('e => getComputedStyle(e).backgroundColor') == 'rgb(11, 43, 22)'
	page.locator('#search').fill('no-such-material')
	assert page.locator('#empty').is_visible()
	page.locator('#search').fill('')
	for zoom in ['1', '3']:
		page.locator('#zoom').select_option(zoom)
		page.set_viewport_size({'width': 390, 'height': 844})
		assert page.evaluate('document.documentElement.scrollWidth <= innerWidth')
	assert not errors, errors
	print(f'PASS: {len(source)} source-matched materials, exact strip dimensions, palette colors, blue water interiors, offline font, search, zoom, backdrop and mobile layout.')
	browser.close()
