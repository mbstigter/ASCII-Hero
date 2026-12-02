from pathlib import Path
import json
from playwright.sync_api import sync_playwright
from reference_page import read_frames, read_ini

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
	assets = {row['asset'] for row in rows}
	assert 'MaterialLibrary.ini' not in assets
	sprite_folder = library.parent / 'Sprites'
	expected_assets = {path.parent.relative_to(sprite_folder).as_posix() for path in sprite_folder.rglob('*_settings.ini')}
	assert assets == expected_assets, (expected_assets - assets, assets - expected_assets)
	assert page.locator('.sprite-row').count() == len(rows)
	assert page.locator('figure').count() == len(variants)
	assert page.locator('section').count() == len({row['category'] for row in rows})
	assert page.locator('#summary').inner_text() == f'{len(assets)} sprites / {len(variants)} previews'
	assert page.evaluate('document.fonts.check("16px SpriteVGA")')
	assert not any('_carried_' in v['clip'] or v['clip'] == 'icon' for v in variants)
	assert {'Plants & foliage', 'Traps & weapons', 'Switches, gates, devices', 'Building blocks'} <= set(categories)
	for asset in ['Vine', 'Pipe']:
		assert next(row for row in rows if row['asset'] == asset)['category'] == 'Climbables & movables'
	climbables = [row['asset'] for row in rows if row['category'] == 'Climbables & movables']
	assert climbables.index('Pipe') == climbables.index('Ladder') + 1
	devices = [row['asset'] for row in rows if row['category'] == 'Switches, gates, devices']
	assert devices.index('Portal') == devices.index('Hatch') + 1
	assert {'Light', 'Light/WallLamp'} <= set(devices)
	assert next(row for row in rows if row['asset'] == 'Light/Torch')['category'] == 'Pickups & equipment'
	for asset, material in [('Light/Torch', 'Wood'), ('Light/WallLamp', 'Steel')]:
		row = next(row for row in rows if row['asset'] == asset)
		assert all(variant['material'] == material for variant in row['variants'])
	page.locator('#search').fill('ancient')
	for asset in ['Light/Torch', 'Light/WallLamp']:
		for variant in next(row for row in rows if row['asset'] == asset)['variants']:
			assert page.get_by_role('img', name=asset + ' / ' + variant['clip'], exact=True).is_hidden()
	page.locator('#search').fill('')
	plants = [row['asset'] for row in rows if row['category'] == 'Plants & foliage']
	assert plants.index('Flower') == plants.index('Plant') + 1
	spike = next(row for row in rows if row['asset'] == 'Spike')
	for variant in spike['variants']:
		direction = variant['clip'].split('_')[-1]
		assert direction in {'up', 'down', 'left', 'right'}
		source = read_frames(sprite_folder / 'Spike' / f"Spike_{variant['clip']}_characters.txt")[0]
		for frame in variant['frames']:
			assert (frame['width'], frame['height']) == ((3, 1) if direction in {'up', 'down'} else (1, 3))
			assert len(frame['cells']) == 3
			assert all(glyph == source[y % len(source)][x % len(source[0])] for x, y, glyph, fore, back in frame['cells'])
			assert len({(fore, back) for x, y, glyph, fore, back in frame['cells']}) == 1
		if variant['clip'].startswith(('industrial_', 'classical_')):
			palette = read_ini('ColorPalette.ini')['Colors']
			assert variant['animated'] and variant['mode'] == 'loop' and variant['seconds'] == 0.5
			assert len(variant['frames']) == 2
			colors = ('T', 'U') if variant['clip'].startswith('industrial_') else ('2', '3')
			assert [frame['cells'][0][3] for frame in variant['frames']] == [palette[color] for color in colors]
			assert all(cell[4] is None for frame in variant['frames'] for cell in frame['cells'])
	assert {v['clip'] for v in spike['variants'] if v['clip'].startswith('industrial_')} == {
		'industrial_up', 'industrial_down', 'industrial_left', 'industrial_right'}
	player_rows = [row for row in rows if row['asset'] == 'Player']
	assert [row['name'] for row in player_rows] == ['Walk', 'Jump', 'Crawl', 'Hang', 'Clamber', 'Climb', 'Swim']
	assert page.locator('.sprite-row h3').first.inner_text() == 'Walk'
	climb = next(row for row in player_rows if row['name'] == 'Climb')
	assert [v['clip'] for v in climb['variants']] == ['climb_down', 'climb_idle', 'climb_up', 'climb_shimmy_down', 'climb_shimmy_idle', 'climb_shimmy_up']
	swim = next(row for row in player_rows if row['name'] == 'Swim')
	assert [v['clip'] for v in swim['variants']] == ['swim_left', 'swim_idle', 'swim_right', 'swim_down', 'swim_up']
	hang = next(row for row in player_rows if row['name'] == 'Hang')
	for variant in hang['variants']:
		assert all((frame['width'], frame['height']) == (3, 3) for frame in variant['frames'])
		canvas = page.get_by_role('img', name='Player / ' + variant['clip'], exact=True)
		figure = canvas.locator('xpath=../..')
		figure.scroll_into_view_if_needed()
		origin = canvas.bounding_box()
		for unused in variant['frames']:
			assert canvas.bounding_box() == origin
			figure.locator('button.frame-control').click()
	idle = page.get_by_role('img', name='Player / hang_idle', exact=True)
	idle.scroll_into_view_if_needed()
	page.evaluate("data.find(r => r.asset === 'Player' && r.name === 'Hang').variants.find(v => v.clip === 'hang_idle').frames[0].width = 5")
	idle_button = idle.locator('xpath=../..').locator('button.frame-control')
	idle_button.click()
	assert idle.evaluate('c => c.width') == 40
	origin = idle.bounding_box()
	for unused in range(3):
		idle_button.click()
		assert idle.bounding_box() == origin
	page.evaluate("data.find(r => r.asset === 'Player' && r.name === 'Hang').variants.find(v => v.clip === 'hang_idle').frames[0].width = 3")
	idle_button.click()
	anchor = next(row for row in rows if row['asset'] == 'AnchorVertical')
	anchor_variants = {v['clip']: v for v in anchor['variants']}
	assert anchor_variants['ancient_down']['frames'] == anchor_variants['ancient_up']['frames']
	assert anchor_variants['industrial_down']['frames'] == anchor_variants['industrial_up']['frames']
	building_clips = {
		'Floor': ['industrial'], 'Wall': ['industrial'], 'Column': ['industrial'],
		'ColumnBase': ['industrial'], 'ColumnCapital': ['industrial'],
		'AnchorVertical': ['industrial_down', 'industrial_up'],
		'AnchorHorizontal': ['industrial_left', 'industrial_right'],
		'Ornament': ['industrial_1', 'industrial_2'],
	}
	palette = read_ini('ColorPalette.ini')['Colors']
	for asset, clips in building_clips.items():
		row = next(row for row in rows if row['asset'] == asset)
		assert {v['clip'] for v in row['variants'] if v['clip'].startswith('industrial')} == set(clips)
		for clip in clips:
			variant = next(v for v in row['variants'] if v['clip'] == clip)
			assert variant['material'] == 'IndustrialStone'
			cells = variant['frames'][0]['cells']
			accented = asset in {'ColumnBase', 'ColumnCapital'}
			assert cells
			for x, y, glyph, fore, back in cells:
				assert back is None or back == palette['K'] or (accented and back == palette['U'])
				expected_fore = 'T' if back == palette['U'] else 'K' if glyph in '▀▄▌▐' else 'L'
				assert fore == palette[expected_fore], (asset, clip, x, y, glyph)
			if accented:
				accent_y = 1 if asset == 'ColumnBase' else 0
				assert [(x, y) for x, y, glyph, fore, back in cells if back == palette['U']] == [(x, accent_y) for x in range(3)]
			if asset in {'Floor', 'Wall', 'Column', 'ColumnBase', 'ColumnCapital'}:
				assert any(cell[2] == 'ж' for cell in cells)
	for row in rows:
		names = [v['clip'] for v in row['variants']]
		defaults = [i for i, name in enumerate(names) if name == 'default' or name.startswith('default_')]
		ancients = [i for i, name in enumerate(names) if name == 'ancient' or name.startswith('ancient_')]
		if defaults and ancients:
			assert max(defaults) < min(ancients), (row['asset'], names)
	torch = next(row for row in rows if row['asset'] == 'Light/Torch')
	torch_names = [variant['clip'] for variant in torch['variants']]
	assert torch_names.index('empty') > max(torch_names.index('off'), torch_names.index('on'))
	jetpack = next(row for row in rows if row['asset'] == 'JetPack')
	assert [v['clip'] for v in jetpack['variants']] == ['inactive', 'firing', 'empty']
	inactive, firing = jetpack['variants'][:2]
	jetpack_folder = sprite_folder / 'JetPack'
	inactive_chars = read_frames(jetpack_folder / 'JetPack_inactive_carried_idle_characters.txt')
	assert inactive['frames'][0]['height'] == len(inactive_chars[0])
	assert [cell[:3] for cell in inactive['frames'][0]['cells']] == [
		[x, y, glyph] for y, line in enumerate(inactive_chars[0]) for x, glyph in enumerate(line) if glyph != ' ']
	layers = [read_frames(jetpack_folder / f'JetPack_firing_carried_idle_{layer}.txt') for layer in ['characters', 'foregroundcolors', 'backgroundcolors']]
	palette = read_ini('ColorPalette.ini')['Colors']
	settings = read_ini(r'Sprites\JetPack\JetPack_settings.ini')
	assert firing['animated'] and firing['mode'] == 'loop'
	assert firing['seconds'] == float(settings['Animation.firing_carried_idle']['FrameDurationSeconds'])
	assert len(firing['frames']) == len(layers[0]) == 2
	for index, frame in enumerate(firing['frames']):
		expected = [[x, y, glyph, palette[layers[1][index][y][x]],
			palette[layers[2][index][y][x]] if y < len(layers[2][index]) and x < len(layers[2][index][y]) and layers[2][index][y][x] != ' ' else None]
			for y, line in enumerate(layers[0][index]) for x, glyph in enumerate(line) if glyph != ' ']
		assert frame['cells'] == expected
	materials = read_ini('MaterialLibrary.ini')
	for asset in ['Door', 'Hatch']:
		row = next(row for row in rows if row['asset'] == asset)
		assert [v['clip'] for v in row['variants']] == ['default_closed', 'default_open', 'classical_closed', 'classical_open', 'industrial_closed', 'industrial_open', 'ancient_closed', 'ancient_open']
		for closed, opened in zip(row['variants'][::2], row['variants'][1::2]):
			assert closed['frames'][0] != opened['frames'][0]
		for variant in row['variants']:
			clip, state = variant['clip'].split('_')
			source = read_frames(sprite_folder / asset / f'{asset}_{clip}_characters.txt')
			frame = source[0 if state == 'closed' else -1]
			cells = variant['frames'][0]['cells']
			assert cells and all(cell[2].strip() or cell[4] for cell in cells if cell[2] == ' ')
			assert any(cell[2].strip() for cell in cells)
			for x, y, glyph, fore, back in cells:
				original = frame[y % len(frame)][x % len(frame[0])]
				material = materials[{'default': 'Wood', 'ancient': 'AncientStone', 'industrial': 'Steel', 'classical': 'Wood'}[clip]]
				assert glyph == (material['Character'] if original == '^' else original)
				if clip == 'industrial':
					assert variant['material'] == 'Steel'
					assert glyph in {' ', 'Ж'} and fore == palette['U'] and back == palette['T']
				if clip == 'classical':
					assert variant['material'] == 'Wood'
					assert glyph in {' ', 'Ш'}
			canvas = page.get_by_role('img', name=asset + ' / ' + variant['clip'], exact=True)
			assert canvas.evaluate("c => c.getContext('2d').getImageData(0, 0, c.width, c.height).data.some((v, i) => i % 4 === 3 && v > 0)")
	pipe = next(row for row in rows if row['asset'] == 'Pipe')
	assert [v['clip'] for v in pipe['variants']] == ['classical_horizontal', 'classical_vertical', 'horizontal', 'industrial_horizontal', 'industrial_vertical', 'vertical', 'ancient_horizontal', 'ancient_vertical']
	for asset in ['Ladder', 'Pipe']:
		row = next(row for row in rows if row['asset'] == asset)
		for orientation in ['horizontal', 'vertical']:
			variant = next(v for v in row['variants'] if v['clip'] == 'industrial_' + orientation)
			assert variant['frames'][0]['cells']
			assert all(cell[3] == palette['T'] for cell in variant['frames'][0]['cells'])
	for asset in ['Button', 'Lever']:
		row = next(row for row in rows if row['asset'] == asset)
		for state, color in [('off', 'L'), ('on', 'E')]:
			variant = next(v for v in row['variants'] if v['clip'] == 'industrial_' + state)
			cells = variant['frames'][0]['cells']
			indicator = [cell for cell in cells if cell[2] == '▪']
			assert len(indicator) == 1 and indicator[0][3:] == [palette[color], palette['T']]
			assert all(cell[3] == palette['T'] for cell in cells if cell[2] != '▪')
	for name, width, height in [('horizontal', 8, 1), ('vertical', 1, 8)]:
		frame = next(v for v in pipe['variants'] if v['clip'] == name)['frames'][0]
		assert (frame['width'], frame['height']) == (width, height)
		assert len(frame['cells']) == width * height
		source = read_frames(sprite_folder / 'Pipe' / f'Pipe_{name}_characters.txt')[0]
		assert all(glyph == source[y % len(source)][x % len(source[0])] for x, y, glyph, fore, back in frame['cells'])
		canvas = page.get_by_role('img', name='Pipe / ' + name, exact=True)
		assert canvas.evaluate("c => c.getContext('2d').getImageData(0, 0, c.width, c.height).data.some((v, i) => i % 4 === 3 && v > 0)")
	for row in rows:
		if row['asset'] != 'Player' and row['category'] != 'Creatures':
			continue
		families = {}
		for variant in row['variants']:
			prefix, _, direction = variant['clip'].rpartition('_')
			families.setdefault(prefix, []).append(direction)
		for directions in families.values():
			order = ['down', 'idle', 'up'] if row['asset'] == 'Player' and row['name'] == 'Climb' else ['left', 'idle', 'right', 'down', 'up']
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
	page.locator('#backdrop').select_option(read_ini('ColorPalette.ini')['Colors']['C'])
	assert page.locator('figure:visible .stage').first.evaluate('(e) => getComputedStyle(e).backgroundColor') == 'rgb(11, 43, 22)'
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
