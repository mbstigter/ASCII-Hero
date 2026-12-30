from pathlib import Path
import ast
import json
from playwright.sync_api import sync_playwright
from reference_page import read_frames, read_ini


def verify_mask_validation():
	# Exercise the generator's pure mask helpers without regenerating or modifying assets.
	tree = ast.parse(Path(__file__).with_name('generate_sprite_library.py').read_text(encoding='utf-8'))
	helpers = ast.Module(body=[node for node in tree.body if isinstance(node, ast.FunctionDef)
		and node.name in {'light_settings', 'light_frames'}], type_ignores=[])
	namespace = {'frames': lambda path: path.blocks}
	exec(compile(helpers, 'mask-helpers', 'exec'), namespace)
	class Mask:
		def __init__(self, blocks):
			self.blocks = blocks
		def exists(self):
			return True
	parse = namespace['light_frames']
	settings = namespace['light_settings']
	assert settings({}) == (0, 0, set())
	assert settings({'light': {'offsetx': '-12', 'offsety': '+3', 'verticalsmoothing': ' Left, rIGHt '}}) == (-12, 3, {'left', 'right'})
	assert settings({'light': {'verticalsmoothing': ''}}) == (0, 0, set())
	clip_settings = {'light': {'offsetx': '3', 'offsety': '4'}, 'light.right': {'offsetx': '-2'}}
	assert settings(clip_settings, 'right') == (-2, 4, set())
	assert settings(clip_settings, 'left') == (3, 4, set())
	assert settings(clip_settings) == (3, 4, set())
	try:
		settings({'light.right': {'offsety': '1.5'}}, 'right')
	except ValueError:
		pass
	else:
		raise AssertionError('Invalid per-clip offset accepted')
	for invalid in ['1.5', 'nan', '', '--1', '++1', '１２']:
		try:
			settings({'light': {'offsetx': invalid}})
		except ValueError:
			pass
		else:
			raise AssertionError(f'Invalid offset accepted: {invalid!r}')
	for invalid in ['true', 'false', '1', 'Left, Sideways', 'Left,']:
		try:
			settings({'light': {'verticalsmoothing': invalid}})
		except ValueError:
			pass
		else:
			raise AssertionError(f'Invalid smoothing accepted: {invalid!r}')
	try:
		settings({'light.on_left': {'verticalsmoothing': 'Left'}})
	except ValueError:
		pass
	else:
		raise AssertionError('Per-clip smoothing override accepted')
	for blocks, count in [([['1'], ['2']], 1), ([['x']], 1), ([['\t']], 1)]:
		try:
			parse(Mask(blocks), count, 0, 0, False)
		except ValueError:
			pass
		else:
			raise AssertionError(f'Malformed mask accepted: {blocks!r}')
	assert parse(Mask([['']]), 1, 0, 0, False)[0]['rectangles'] == []
	assert [rect[-1] for rect in parse(Mask([['0123456789']]), 1, 0, 0, False)[0]['rectangles']] == [1, .1, .2, .3, .4, .5, .6, .7, .8, .9]
	assert parse(Mask([['0']]), 1, -2, -3, True)[0]['rectangles'] == [
		[-2, -3.5, 1, .5, .25], [-2, -3, 1, .5, .75],
		[-2, -2.5, 1, .5, .75], [-2, -2, 1, .5, .25]]


def stretched_bar_mask(lines, settings, clip, art, offsets):
	# A light bar preview shows 6 (horizontal) or 3 (vertical) bar cells between its two end caps; the mask's
	# columns/rows beside the bar stay, and its single middle column/row is repeated to match.
	horizontal = settings['Layout.' + clip]['TileAxis'] == 'Horizontal'
	caps = int(settings['Layout']['StartLength']), int(settings['Layout']['EndLength'])
	extra = (6 if horizontal else 3) + sum(caps) - (max(map(len, art)) if horizontal else len(art))
	if horizontal:
		width = max(map(len, lines))
		head = caps[0] - offsets[0]
		lines = [line.ljust(width) for line in lines]
		assert width - head - (width - (max(map(len, art)) - caps[1] - offsets[0])) == 1
		return [line[:head + 1] + line[head] * extra + line[head + 1:] for line in lines]
	head = caps[0] - offsets[1]
	assert len(lines) - head - (len(lines) - (len(art) - caps[1] - offsets[1])) == 1
	return lines[:head + 1] + [lines[head]] * extra + lines[head + 1:]


def verify_authored_lights(page, rows, sprite_folder):
	palette = read_ini('ColorPalette.ini')['Colors']
	for asset in ['Light', 'Light/Torch', 'Light/WallLamp', 'Light/Flashlight', 'Light/LightBar', 'PowerUp/Invincibility']:
		row = next(row for row in rows if row['asset'] == asset)
		folder = sprite_folder / Path(asset)
		stem = folder.name
		settings = read_ini(str(folder.relative_to(library.parent) / f'{stem}_settings.ini'))
		light_settings = settings.get('Light', {})
		facings = {name.strip().lower() for name in light_settings.get('VerticalSmoothing', '').split(',')}
		for variant in row['variants']:
			canvas = page.get_by_role('img', name=asset + ' / ' + variant['clip'], exact=True)
			figure = canvas.locator('xpath=../..')
			figure.scroll_into_view_if_needed()
			origin = canvas.bounding_box()
			images = []
			for index, frame in enumerate(variant['frames']):
				source_clip = frame.get('sourceClip', variant['sourceClip'])
				source_index = frame.get('sourceFrame', index)
				assert '_carried_' not in source_clip
				animation = {**settings.get('Animation', {}), **settings.get('Animation.' + source_clip, {})}
				if 'presentation' not in variant or 'FrameDurationSeconds' in animation or 'CellsPerFrame' in animation:
					assert frame.get('seconds', variant['seconds']) == float(animation.get('FrameDurationSeconds', .2))
				else:
					assert frame['seconds'] == 1.0
				if 'presentation' not in variant:
					assert variant['mode'] == animation.get('Mode', 'Loop').lower()
				assert canvas.get_attribute('data-source-clip') == source_clip
				assert int(canvas.get_attribute('data-source-frame')) == source_index
				chars = read_frames(folder / f'{stem}_{source_clip}_characters.txt')
				mask_path = folder / f'{stem}_{source_clip}_light.txt'
				clip_light = settings.get('Light.' + source_clip, {})
				ox, oy = [int(clip_light.get(key, light_settings.get(key, '0'))) for key in ['OffsetX', 'OffsetY']]
				if variant['clip'] in {'off', 'empty'}:
					assert 'light' not in frame and not mask_path.exists()
				if not mask_path.exists():
					assert 'light' not in frame
				else:
					masks = read_frames(mask_path)
					assert len(masks) == len(chars)
					lines = masks[source_index]
					if asset == 'Light/LightBar':
						lines = stretched_bar_mask(lines, settings, source_clip, chars[source_index], (ox, oy))
					light = frame['light']
					assert (light['width'], light['height']) == (max(map(len, lines), default=0), len(lines))
					assert (light['offsetX'], light['offsetY']) == (ox, oy)
					smooth = source_clip.rpartition('_')[2].lower() in facings
					assert light['smoothed'] == smooth
					strengths = {(x, y): 1 if digit == '0' else int(digit) / 10
						for y, line in enumerate(lines) for x, digit in enumerate(line) if digit != ' '}
					if smooth:
						candidates = {(x, half) for x, y in strengths for half in range(y * 2 - 1, y * 2 + 3)}
						expected = {}
						for x, half in candidates:
							y = half // 2
							neighbor = y - 1 if half % 2 == 0 else y + 1
							expected[x + ox, half / 2 + oy, 1, .5] = .75 * strengths.get((x, y), 0) + .25 * strengths.get((x, neighbor), 0)
					else:
						expected = {(x + ox, y + oy, 1, 1): value for (x, y), value in strengths.items()}
					actual = {tuple(rect[:4]): rect[4] for rect in light['rectangles']}
					assert actual.keys() == expected.keys()
					assert all(abs(actual[key] - value) < 1e-12 for key, value in expected.items())
					assert canvas.evaluate('''(c, rects) => {
						const ox = Number(c.dataset.originX), oy = Number(c.dataset.originY);
						return rects.every(([x, y, w, h]) => x * 8 + ox >= 0 && y * 16 + oy >= 0
							&& (x + w) * 8 + ox <= c.width && (y + h) * 16 + oy <= c.height);
					}''', light['rectangles'])
					visible_glow = canvas.evaluate('''(c, frame) => {
						const ox = Number(c.dataset.originX), oy = Number(c.dataset.originY);
						const ctx = c.getContext('2d');
						let tested = 0;
						for (const [x, y, w, h, strength] of frame.light.rectangles) {
							if (frame.cells.some(cell => cell[0] === Math.floor(x) && cell[1] === Math.floor(y))) continue;
							const pixel = ctx.getImageData((x + w / 2) * 8 + ox, (y + h / 2) * 16 + oy, 1, 1).data;
							if (Math.abs(pixel[0] - strength * .5 * 255) > 1 || pixel[0] !== pixel[1] || pixel[1] !== pixel[2]) return false;
							tested++;
						}
						return tested > 0;
					}''', frame)
					assert visible_glow, (asset, source_clip, source_index)
				assert canvas.evaluate('''(c, cells) => {
					const ctx = c.getContext('2d'), ox = Number(c.dataset.originX), oy = Number(c.dataset.originY);
					return cells.filter(cell => cell[2].trim()).every(([x, y, glyph, color]) => {
						if (x * 8 + ox < 0 || y * 16 + oy < 0 || (x + 1) * 8 + ox > c.width || (y + 1) * 16 + oy > c.height) return false;
						const rgb = color.slice(1).match(/../g).map(v => parseInt(v, 16));
						const pixels = ctx.getImageData(x * 8 + ox, y * 16 + oy, 8, 16).data;
						return pixels.some((v, i) => i % 4 === 0 && v === rgb[0] && pixels[i + 1] === rgb[1] && pixels[i + 2] === rgb[2]);
					});
				}''', frame['cells']), (asset, source_clip, source_index)
				assert figure.locator('.dimensions').first.inner_text() == f"{frame['width']} x {frame['height']} cells"
				assert canvas.bounding_box() == origin, (asset, variant['clip'])
				images.append(canvas.evaluate("c => Array.from(c.getContext('2d').getImageData(0, 0, c.width, c.height).data)"))
				if len(variant['frames']) > 1:
					figure.locator('button.frame-control').click()
			if variant['clip'] == 'on' and asset in {'Light/Torch', 'Light/WallLamp'}:
				assert images[0] != images[1], asset
			if asset == 'Light/WallLamp' and variant['clip'] == 'on':
				assert [frame['cells'] for frame in variant['frames']] == [variant['frames'][0]['cells']] * len(variant['frames'])
			if asset == 'Light/Flashlight':
				for frame in variant['frames']:
					source_clip = frame.get('sourceClip', variant['sourceClip'])
					chars = read_frames(folder / f'{stem}_{source_clip}_characters.txt')[frame.get('sourceFrame', 0)]
					fore = read_frames(folder / f'{stem}_{source_clip}_foregroundcolors.txt')
					default = settings['Colors']['DefaultForegroundColor']
					assert (frame['width'], frame['height']) == (max(map(len, chars)), len(chars))
					expected = [[x, y, glyph, palette[fore[0][y][x] if fore and y < len(fore[0]) and x < len(fore[0][y]) and fore[0][y][x] != ' ' else default], None]
						for y, line in enumerate(chars) for x, glyph in enumerate(line) if glyph != ' ']
					assert frame['cells'] == expected
	page.locator('#search').fill('Light/Flashlight')
	canvases = [page.get_by_role('img', name='Light/Flashlight / ' + state, exact=True) for state in ['off', 'on', 'empty']]
	canvases[0].scroll_into_view_if_needed()
	origins = [canvas.bounding_box() for canvas in canvases]
	page.locator('#animate').check()
	for index, facing in [(1, 'idle'), (2, 'right'), (1, 'idle'), (0, 'left')]:
		page.wait_for_function('''index => previews.filter(p => p.variant.presentation).every(p => p.index === index)''', arg=index)
		for state, canvas, origin in zip(['off', 'on', 'empty'], canvases, origins):
			assert canvas.get_attribute('data-source-clip') == state + '_' + facing
			assert canvas.bounding_box() == origin
	page.locator('#animate').uncheck()
	page.locator('#search').fill('Light/Torch')
	torch = page.get_by_role('img', name='Light/Torch / on', exact=True)
	torch.scroll_into_view_if_needed()
	before = torch.evaluate("c => c.toDataURL()")
	page.locator('#animate').check()
	page.wait_for_function('''before => previews.find(p => p.variant.sourceClip === 'on' && p.variant.material === 'Wood').canvas.toDataURL() !== before''', arg=before)
	page.locator('#animate').uncheck()
	page.locator('#backdrop').select_option(palette['C'])
	assert torch.evaluate('c => Array.from(c.getContext("2d").getImageData(0, 0, 1, 1).data)') == [11, 43, 22, 255]
	page.locator('#zoom').select_option('3')
	assert torch.evaluate('c => parseInt(c.style.width) === c.width * 3 && getComputedStyle(c).imageRendering === "pixelated"')
	page.locator('#zoom').select_option('1')
	page.locator('#backdrop').select_option('#000000')
	page.locator('#search').fill('')


verify_mask_validation()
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
	assert {'Flora', 'Traps & weapons', 'Switches, gates, devices', 'Building blocks'} <= set(categories)
	for asset in ['Vine', 'Pipe']:
		assert next(row for row in rows if row['asset'] == asset)['category'] == 'Climbables & movables'
	climbables = [row['asset'] for row in rows if row['category'] == 'Climbables & movables']
	assert climbables.index('Pipe') == climbables.index('Ladder') + 1
	devices = [row['asset'] for row in rows if row['category'] == 'Switches, gates, devices']
	assert devices.index('Portal') == devices.index('Hatch') + 1
	scenery = [row['asset'] for row in rows if row['category'] == 'Scenery & markers']
	assert scenery.index('CompletionMedal') == scenery.index('WorldEnd') + 1
	medal = next(row for row in rows if row['asset'] == 'CompletionMedal')
	assert [variant['clip'] for variant in medal['variants']] == ['bronze', 'silver', 'gold']
	for variant in medal['variants']:
		authored = read_frames(sprite_folder / 'CompletionMedal' / f"CompletionMedal_{variant['clip']}_characters.txt")
		assert variant['animated'] and variant['mode'] == 'pingpong' and variant['seconds'] == 0.15
		assert len(variant['frames']) == len(authored)
		for frame, lines in zip(variant['frames'], authored):
			assert (frame['width'], frame['height']) == (max(map(len, lines)), len(lines))
			assert [(x, y, glyph) for x, y, glyph, fore, back in frame['cells']] == [
				(x, y, glyph) for y, line in enumerate(lines) for x, glyph in enumerate(line) if glyph != ' ']
		assert page.get_by_role('img', name='CompletionMedal / ' + variant['clip'], exact=True).is_visible()
	assert {'Light', 'Light/WallLamp'} <= set(devices)
	assert next(row for row in rows if row['asset'] == 'Light/Torch')['category'] == 'Pickups & equipment'
	flashlight = next(row for row in rows if row['asset'] == 'Light/Flashlight')
	assert [variant['clip'] for variant in flashlight['variants']] == ['off', 'on', 'empty']
	for variant in flashlight['variants']:
		assert [frame['sourceClip'] for frame in variant['frames']] == [variant['clip'] + '_' + facing for facing in ['left', 'idle', 'right']]
		assert [frame['sourceFrame'] for frame in variant['frames']] == [0, 0, 0]
		assert variant['animated'] and variant['mode'] == 'pingpong' and variant['start'] == 0
		assert [frame['seconds'] for frame in variant['frames']] == [1.0] * 3
	verify_authored_lights(page, rows, sprite_folder)
	for asset, material in [('Light/Torch', 'Wood'), ('Light/WallLamp', 'Steel')]:
		row = next(row for row in rows if row['asset'] == asset)
		assert all(variant['material'] == material for variant in row['variants'])
	page.locator('#search').fill('ancient')
	for asset in ['Light/Torch', 'Light/WallLamp']:
		for variant in next(row for row in rows if row['asset'] == asset)['variants']:
			assert page.get_by_role('img', name=asset + ' / ' + variant['clip'], exact=True).is_hidden()
	page.locator('#search').fill('')
	plants = [row['asset'] for row in rows if row['category'] == 'Flora']
	assert plants.index('Flower') == plants.index('Plant') + 1
	assert 'WallPlant' not in assets
	foliage = next(row for row in rows if row['asset'] == 'Foliage')
	assert foliage['category'] == 'Flora'
	assert {v['clip'] for v in foliage['variants']} == {
		orientation + '_' + color for orientation in ('floor', 'hanging', 'leftwall', 'rightwall')
		for color in ('brown', 'green')}
	for variant in foliage['variants']:
		dimensions = (2, 8) if 'wall_' in variant['clip'] else (16, 2)
		assert all((frame['width'], frame['height']) == dimensions for frame in variant['frames'])
		assert page.get_by_role('img', name='Foliage / ' + variant['clip'], exact=True).is_visible()
	grass = next(row for row in rows if row['asset'] == 'Grass')
	assert {v['clip'] for v in grass['variants']} == {
		orientation + '_' + color for orientation in ('floor', 'hanging', 'leftwall', 'rightwall')
		for color in ('brown', 'green', 'toxic')}
	for variant in grass['variants']:
		if variant['clip'].startswith(('leftwall_', 'rightwall_')):
			assert all((frame['width'], frame['height']) == (4, 8) for frame in variant['frames'])
			assert page.get_by_role('img', name='Grass / ' + variant['clip'], exact=True).is_visible()
	platform = next(row for row in rows if row['asset'] == 'Platform')
	assert platform['category'] == 'Building blocks'
	assert [variant['clip'] for variant in platform['variants']] == ['industrial', 'classical', 'ancient']
	palette = read_ini('ColorPalette.ini')['Colors']
	materials = read_ini('MaterialLibrary.ini')
	interface = read_ini('InterfaceColors.ini')
	interface_color = interface['Defaults']['Foreground']
	fallback = interface[interface_color][interface_color + 'Normal']
	for variant in platform['variants']:
		folder = sprite_folder / 'Platform'
		prefix = 'Platform_' + variant['clip']
		chars = read_frames(folder / (prefix + '_characters.txt'))[0]
		fore = read_frames(folder / (prefix + '_foregroundcolors.txt'))[0]
		back = read_frames(folder / (prefix + '_backgroundcolors.txt'))[0]
		material = materials[variant['material']]
		frame = variant['frames'][0]
		assert (frame['width'], frame['height']) == (7, len(chars))
		positions = [0, 1, 2, 3, 1, 2, 4]
		expected = []
		for x, source in enumerate(positions):
			for y, line in enumerate(chars):
				glyph = line.ljust(5)[source]
				if glyph == '.':
					continue
				if glyph == '^':
					glyph = material['Character']
				fore_code = fore[y].ljust(5)[source]
				back_code = back[y].ljust(5)[source]
				fg = palette.get(fore_code, palette.get(material.get('ForegroundColor'), fallback))
				bg = palette.get(back_code)
				expected.append([x, y, glyph, fg, bg])
		assert frame['cells'] == expected
		half_block_color = palette[{'industrial': 'K', 'classical': '3', 'ancient': 'Z'}[variant['clip']]]
		half_blocks = [cell for cell in frame['cells'] if cell[2] in '▐▌▀▄']
		assert len(half_blocks) == 7
		assert all(fore == half_block_color and back is None for x, y, glyph, fore, back in half_blocks)
		assert page.get_by_role('img', name='Platform / ' + variant['clip'], exact=True).is_visible()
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
			assert variant['animated'] and variant['mode'] == 'loop' and variant['seconds'] == 0.08
			assert len(variant['frames']) == 2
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
		assert all((frame['width'], frame['height']) == (5, 3) for frame in variant['frames'])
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
			if asset == 'Ornament' and clip == 'industrial_1':
				assert (variant['frames'][0]['width'], variant['frames'][0]['height']) == (8, 6)
			assert variant['frames'][0]['cells']
	for row in rows:
		if row['asset'] == 'Player' or row['category'] == 'Creatures':
			continue
		names = [v['clip'] for v in row['variants']]
		def rank(name):
			for index, style in enumerate(('industrial', 'classical', 'ancient'), start=1):
				if name == style or name.startswith(style + '_'):
					return index
			return 0
		assert [rank(name) for name in names] == sorted(rank(name) for name in names), (row['asset'], names)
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
		assert [v['clip'] for v in row['variants']] == ['default_closed', 'default_open', 'industrial_closed', 'industrial_open', 'classical_closed', 'classical_open', 'ancient_closed', 'ancient_open']
		for closed, opened in zip(row['variants'][::2], row['variants'][1::2]):
			assert closed['frames'][0] != opened['frames'][0]
		for variant in row['variants']:
			clip, state = variant['clip'].split('_')
			if asset == 'Hatch':
				assert variant['frames'][0]['width'] == 7, variant['clip']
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
				if clip == 'classical':
					assert variant['material'] == 'Wood'
			canvas = page.get_by_role('img', name=asset + ' / ' + variant['clip'], exact=True)
			assert canvas.evaluate("c => c.getContext('2d').getImageData(0, 0, c.width, c.height).data.some((v, i) => i % 4 === 3 && v > 0)")
	pipe = next(row for row in rows if row['asset'] == 'Pipe')
	assert [v['clip'] for v in pipe['variants']] == ['horizontal', 'vertical', 'industrial_horizontal', 'industrial_vertical', 'classical_horizontal', 'classical_vertical', 'ancient_horizontal', 'ancient_vertical']
	ladder = next(row for row in rows if row['asset'] == 'Ladder')
	for orientation, expected in [('horizontal', (8, 2)), ('vertical', (3, 8))]:
		ancient = next(v for v in ladder['variants'] if v['clip'] == 'ancient_' + orientation)
		assert all((frame['width'], frame['height']) == expected for frame in ancient['frames'])
		for style in ['default', 'industrial', 'classical']:
			variant = next(v for v in ladder['variants'] if v['clip'] == (style + '_' if style != 'default' else '') + orientation)
			assert all((frame['width'], frame['height']) == expected for frame in variant['frames']), variant['clip']
	for asset in ['Ladder', 'Pipe']:
		row = next(row for row in rows if row['asset'] == asset)
		for orientation in ['horizontal', 'vertical']:
			variant = next(v for v in row['variants'] if v['clip'] == 'industrial_' + orientation)
			assert variant['frames'][0]['cells']
	for asset in ['Rope', 'Chain']:
		row = next(row for row in rows if row['asset'] == asset)
		for variant in row['variants']:
			axis = 'horizontal' if 'horizontal' in variant['clip'] else 'vertical'
			expected = (6, 1) if axis == 'horizontal' else (1, 6)
			assert all((frame['width'], frame['height']) == expected for frame in variant['frames']), variant['clip']
	vine = next(row for row in rows if row['asset'] == 'Vine')
	variant = next(v for v in vine['variants'] if v['clip'] == 'vertical')
	assert all((frame['width'], frame['height']) == (1, 6) for frame in variant['frames'])
	laser = next(row for row in rows if row['asset'] == 'Laser')
	for variant in laser['variants']:
		axis = 'horizontal' if variant['clip'] in {'left', 'right'} else 'vertical'
		expected = (6, 1) if axis == 'horizontal' else (1, 6)
		assert all((frame['width'], frame['height']) == expected for frame in variant['frames']), variant['clip']
	for asset in ['Button', 'Lever']:
		row = next(row for row in rows if row['asset'] == asset)
		assert [v['clip'] for v in row['variants']] == [
			'off', 'on', 'industrial_off', 'industrial_on',
			'classical_off', 'classical_on', 'ancient_off', 'ancient_on']
		for state in ['off', 'on']:
			variant = next(v for v in row['variants'] if v['clip'] == 'industrial_' + state)
			folder = sprite_folder / asset
			stem = f'{asset}_industrial_{state}'
			chars, fore, back = [read_frames(folder / f'{stem}_{layer}.txt')[0]
				for layer in ['characters', 'foregroundcolors', 'backgroundcolors']]
			def color_at(layer, y, x):
				return palette[layer[y][x]] if y < len(layer) and x < len(layer[y]) and layer[y][x] != ' ' else None
			expected = [[x, y, glyph, color_at(fore, y, x), color_at(back, y, x)]
				for y, line in enumerate(chars) for x, glyph in enumerate(line) if glyph != ' ']
			assert variant['frames'][0]['cells'] == expected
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
	print(f'PASS: offline font/rendering, {len(assets)}-asset completeness, {len(variants)} previews, authored mask validation/source agreement, visible uncropped glow, flame/mask synchronization, flashlight off/on facing cycles, frame stepping, animation, category/search filters, zoom, backdrop and mobile layout; no browser errors.')
	browser.close()
