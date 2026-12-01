from pathlib import Path
import json
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[2]
library = root / 'ASCII Hero' / 'ASCII Hero.Client' / 'wwwroot' / 'Assets' / 'Global' / 'SpriteLibrary.htm'
with sync_playwright() as p:
	browser = p.chromium.launch(channel='msedge', headless=True)
	page = browser.new_page(viewport={'width': 1500, 'height': 1100}, device_scale_factor=1)
	errors = []
	page.on('pageerror', lambda error: errors.append(str(error)))
	page.goto(library.as_uri())
	page.wait_for_selector('html[data-ready="true"]')
	assert page.locator('#error').is_hidden()
	rows = json.loads(page.locator('#sprite-data').text_content())
	categories = list(dict.fromkeys(row['category'] for row in rows))
	variants = [v for category in categories for row in rows if row['category'] == category for v in row['variants']]
	assets = {row['asset'] for row in rows if row['asset'] != 'MaterialLibrary.ini'}
	sprite_folder = library.parent / 'Sprites'
	expected_assets = {path.parent.relative_to(sprite_folder).as_posix() for path in sprite_folder.rglob('*_settings.ini')}
	assert assets == expected_assets, (expected_assets - assets, assets - expected_assets)
	assert page.locator('.sprite-row').count() == len(rows)
	assert page.locator('figure').count() == len(variants)
	assert page.locator('section').count() == len({row['category'] for row in rows})
	assert page.locator('#summary').inner_text() == f'{len(assets)} sprites / {len(variants)} previews incl. materials'
	assert page.evaluate('document.fonts.check("16px SpriteVGA")')
	assert not any(v['clip'].startswith('carried') or v['clip'] == 'icon' for v in variants)
	player_rows = [row for row in rows if row['asset'] == 'Player']
	assert [row['name'] for row in player_rows] == ['Walk', 'Jump', 'Crawl', 'Hang', 'Clamber', 'Climb', 'Swim']
	assert page.locator('.sprite-row h3').first.inner_text() == 'Walk'
	for row in rows:
		if row['asset'] != 'Player' and row['category'] != 'Creatures':
			continue
		families = {}
		for variant in row['variants']:
			prefix, _, direction = variant['clip'].rpartition('_')
			families.setdefault(prefix, []).append(direction)
		for directions in families.values():
			order = ['left', 'down', 'idle', 'up', 'right'] if row['asset'] == 'Player' and row['name'] == 'Swim' else ['left', 'idle', 'right', 'down', 'up']
			expected = [d for d in order if d in directions]
			assert directions == expected, (row['name'], directions)
	for variant in variants:
		assert 0 <= variant['start'] < len(variant['frames'])
		assert variant['frames'][variant['start']]['height'] > 0, variant['clip']
	rendered = page.locator('canvas').evaluate_all('''canvases => canvases.map(canvas => {
		const bytes = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data;
		return bytes.some((value, i) => i % 4 === 3 && value > 0);
	})''')
	for variant, visible in zip(variants, rendered, strict=True):
		expected_visible = any(c[2].strip() or c[4] for c in variant['frames'][variant['start']]['cells'])
		assert visible == bool(expected_visible), variant['clip']
	category = rows[0]['category']
	page.get_by_role('button', name=category, exact=True).click()
	assert page.locator('section:visible').count() == 1
	assert page.locator('.sprite-row:visible').count() == sum(row['category'] == category for row in rows)
	frame = page.locator('figure:visible button.frame-control').first
	before = frame.inner_text()
	frame.click()
	assert frame.inner_text() != before
	stepped = frame.inner_text()
	frame_name = frame.get_attribute('aria-label')
	page.locator('#animate').check()
	page.wait_for_function('''args => [...document.querySelectorAll('button.frame-control')]
		.find(e => e.getAttribute('aria-label') === args[0]).textContent !== args[1]''', arg=[frame_name, stepped])
	page.locator('#animate').uncheck()
	page.get_by_role('button', name='All', exact=True).click()
	search_text = rows[0]['asset'].lower()
	page.locator('#search').fill(search_text)
	expected_previews = sum(search_text in ' '.join([row['category'], row['asset'], row['name'], v['clip'], v['material']]).lower() for row in rows for v in row['variants'])
	assert page.locator('figure:visible').count() == expected_previews
	page.locator('#zoom').select_option('2')
	assert page.locator('figure:visible canvas').first.evaluate('(c) => parseInt(c.style.width) === c.width * 2')
	page.locator('#backdrop').select_option('#D9A57E')
	assert page.locator('figure:visible .stage').first.evaluate('(e) => getComputedStyle(e).backgroundColor') == 'rgb(217, 165, 126)'
	page.locator('#search').fill('no-such-sprite-123')
	assert page.locator('#empty').is_visible()
	assert page.locator('section:visible').count() == 0
	page.locator('#search').fill('')
	page.locator('#zoom').select_option('1')
	page.locator('#backdrop').select_option('#000000')
	page.set_viewport_size({'width': 390, 'height': 844})
	assert page.evaluate('document.documentElement.scrollWidth <= innerWidth')
	assert not errors, errors
	print(f'PASS: offline font/rendering, {len(assets)}-asset completeness, {len(variants)} previews, frame stepping, animation, category/search filters, zoom, backdrop and mobile layout; no browser errors.')
	browser.close()
