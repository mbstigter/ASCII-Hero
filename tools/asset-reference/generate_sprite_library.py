from pathlib import Path

from reference_page import GLOBAL, apply_backdrops, apply_font, date_label, embed_json, read_frames as frames

def ini(path):
	sections = {}
	section = {}
	for line in path.read_text(encoding='utf-8-sig').splitlines():
		line = line.split(';', 1)[0].strip()
		if line.startswith('[') and line.endswith(']'):
			section = sections.setdefault(line[1:-1].lower(), {})
		elif '=' in line:
			key, value = line.split('=', 1)
			section[key.strip().lower()] = value.strip().strip('\"\'')
	return sections

palette = ini(GLOBAL / 'ColorPalette.ini')['colors']
materials = ini(GLOBAL / 'MaterialLibrary.ini')
interface = ini(GLOBAL / 'InterfaceColors.ini')
interface_name = interface['defaults']['foreground'].lower()
fallback = interface[interface_name][interface_name + 'normal']
categories = [
	('Player', ['Player']),
	('Creatures', ['Snake', 'Scorpion', 'Bird/Cardinal', 'Bird/Lovebird', 'Bird/Raven', 'Bird/Silvereye',
		'Fish/Bluetang', 'Fish/Emerald', 'Fish/Goldfish', 'Fish/Piranha', 'Fish/Shark',
		'Insect/BlackAnt', 'Insect/FireAnt', 'Insect/Killerbee']),
	('Flora', ['Plant', 'Flower', 'Grass', 'Foliage', 'Tree']),
	('Traps & weapons', ['Spike', 'Chainsaw', 'Laser']),
	('Switches, gates, devices', ['Button', 'Lever', 'Door', 'Hatch', 'Portal', 'Fan', 'Conveyor', 'Light', 'Light/WallLamp', 'Light/LightBar']),
	('Pickups & equipment', ['Diamond', 'Ring', 'PowerUp/Invincibility', 'PowerUp/SpeedBoost', 'PowerUp/HighJump', 'Key', 'HealthPack', 'Light/Torch', 'Light/Flashlight', 'JetPack', 'JetFuel', 'LampOil', 'Battery']),
	('Building blocks', ['Floor', 'Platform', 'Wall', 'Column', 'ColumnBase', 'ColumnCapital',
		'AnchorHorizontal', 'AnchorVertical', 'Ornament']),
	('Climbables & movables', ['Ladder', 'Pipe', 'Rope', 'Chain', 'Vine', 'Crate', 'Ball', 'Rock']),
	('Scenery & markers', ['WaterSurface', 'Checkpoint', 'WorldEnd', 'CompletionMedal']),
]

# Bar cells (not counting the fixed end caps) shown in a light bar preview, by tile axis.
LIGHT_BAR_CELLS = {'horizontal': 6, 'vertical': 3}

# Cells covered by the preview of a repeating sprite along its tile axis. Ladders match the ancient
# artwork's bounds, so the shorter repeating styles are easy to compare.
PREVIEW_SPANS = {'Spike': 3, 'Rope': 6, 'Chain': 6, 'Vine': 6, 'Laser': 6, 'Hatch': 7, 'Ladder': 8, 'Pipe': 8, 'Door': 8}

def resolve(*codes, default=None):
	for code in codes:
		if not code or code == ' ':
			continue
		if code.lower() == 'none':
			return None
		if code.lower() in palette:
			return palette[code.lower()]
		raise ValueError(f'Unknown palette code: {code!r}')
	return default

def light_settings(settings, clip=''):
	for section, values in settings.items():
		if section.startswith('light.') and 'verticalsmoothing' in values:
			raise ValueError(f'[{section}] VerticalSmoothing overrides are not supported')
	light = settings.get('light', {})
	# A clip's own [Light.{clip}] offsets win over the sprite-wide [Light] ones, one axis at a time.
	clip_light = settings.get('light.' + clip.lower(), {}) if clip else {}
	offsets = []
	for key in ('offsetx', 'offsety'):
		section = 'Light.' + clip if key in clip_light else 'Light'
		text = clip_light.get(key, light.get(key, '0'))
		digits = text[1:] if text.startswith(('+', '-')) else text
		if not digits.isascii() or not digits.isdigit():
			raise ValueError(f'[{section}] {key} must be a whole number: {text!r}')
		offsets.append(int(text))
	facings = {value.strip().lower() for value in light.get('verticalsmoothing', '').split(',')} if light.get('verticalsmoothing', '').strip() else set()
	if not facings <= {'left', 'idle', 'right', 'up', 'down'}:
		raise ValueError('[Light] VerticalSmoothing must list Idle, Left, Right, Up or Down')
	return offsets[0], offsets[1], facings


def tile_positions(length, span, start, end):
	# The source position shown at each of `span` positions: fixed ends around a repeating middle.
	return [position if position < start else length - (span - position) if position >= span - end
		else start + (position - start) % (length - start - end) for position in range(span)]


def light_frames(path, count, offset_x, offset_y, smooth, tile=None):
	if not path.exists():
		return [None] * count
	masks = frames(path)
	if len(masks) != count:
		raise ValueError(f'{path}: light frame count {len(masks)} does not match artwork {count}')
	result = []
	for lines in masks:
		if tile:
			lines = tile(lines)
		strengths = {}
		for y, line in enumerate(lines):
			for x, digit in enumerate(line):
				if digit == ' ':
					continue
				if digit not in '0123456789':
					raise ValueError(f'{path}: invalid light digit {digit!r} at ({x}, {y})')
				strengths[x, y] = 1 if digit == '0' else int(digit) / 10
		rectangles = []
		if smooth:
			halves = {}
			for (x, y), strength in strengths.items():
				for half, weight in ((y * 2 - 1, .25), (y * 2, .75), (y * 2 + 1, .75), (y * 2 + 2, .25)):
					halves[x, half] = halves.get((x, half), 0) + strength * weight
			rectangles = [[x + offset_x, half / 2 + offset_y, 1, .5, strength]
				for (x, half), strength in sorted(halves.items())]
		else:
			rectangles = [[x + offset_x, y + offset_y, 1, 1, strength]
				for (x, y), strength in strengths.items()]
		result.append({'width': max(map(len, lines), default=0), 'height': len(lines),
			'offsetX': offset_x, 'offsetY': offset_y, 'smoothed': smooth, 'rectangles': rectangles})
	return result


def render_clip(path, settings, stem, name, layout, colors, empty, material_char, default_material):
	source_clip = path.name[len(stem) + 1:-len('_characters.txt')]
	clip_material = settings.get('physics.' + source_clip.lower(), {}).get('defaultmaterial')
	material_name = clip_material if clip_material is not None else default_material
	# The ancient gate/pipe kit is placed as sandstone in the shipped world.
	if clip_material is None and stem in {'Door', 'Hatch', 'Pipe'} and source_clip.startswith('ancient'):
		material_name = 'AncientStone'
	material = materials.get(material_name.lower(), {})
	char_frames = frames(path)
	fore_frames = frames(path.with_name(path.name.replace('_characters', '_foregroundcolors')))
	back_frames = frames(path.with_name(path.name.replace('_characters', '_backgroundcolors')))
	offset_x, offset_y, facings = light_settings(settings, source_clip)
	_, separator, facing = source_clip.rpartition('_')
	axis = settings.get('layout.' + source_clip.lower(), {}).get('tileaxis', layout.get('tileaxis', 'none')).lower()
	# A light bar preview is stretched to a few bar cells between its fixed ends, glow included.
	bar_span = bar_start = bar_end = bar_art = 0
	tile = None
	if name == 'Light/LightBar' and axis in LIGHT_BAR_CELLS:
		horizontal = axis == 'horizontal'
		bar_start, bar_end = [int(settings.get('layout.' + source_clip.lower(), {}).get(key, layout.get(key, '0')))
			for key in ('startlength', 'endlength')]
		bar_span = LIGHT_BAR_CELLS[axis] + bar_start + bar_end
		bar_art = max(map(len, char_frames[0])) if horizontal else len(char_frames[0])
		bar_offset = offset_x if horizontal else offset_y
		def tile(lines):
			mask_length = max(map(len, lines), default=0) if horizontal else len(lines)
			positions = tile_positions(mask_length, mask_length + bar_span - bar_art,
				bar_start - bar_offset, mask_length - (bar_art - bar_end - bar_offset))
			if horizontal:
				return [''.join(line.ljust(mask_length)[position] for position in positions) for line in lines]
			return [lines[position] for position in positions]
	masks = light_frames(path.with_name(path.name.replace('_characters', '_light')), len(char_frames),
		offset_x, offset_y, bool(separator) and facing.lower() in facings, tile)
	animation = {**settings.get('animation', {}), **settings.get('animation.' + source_clip.lower(), {})}
	default_frame = int(animation.get('defaultframe', len(char_frames) - 1 if animation.get('reverse') == 'true' else 0))
	default_frame = min(default_frame, len(char_frames) - 1)
	rendered = []
	for index, lines in enumerate(char_frames):
		width = max(map(len, lines), default=0)
		cells = []
		def code_at(layer, y, x):
			if index >= len(layer) or y >= len(layer[index]) or x >= len(layer[index][y]):
				return None
			code = layer[index][y][x]
			return None if code == empty else code
		for y, line in enumerate(lines):
			for x, char in enumerate(line):
				if char == empty:
					continue
				glyph = material.get('character', char) if char == material_char else char
				fore = resolve(code_at(fore_frames, y, x), colors.get('defaultforegroundcolor'), material.get('foregroundcolor'), default=fallback)
				back = resolve(code_at(back_frames, y, x), colors.get('defaultbackgroundcolor'), material.get('backgroundcolor'))
				cells.append([x, y, glyph, fore, back])
		axis = settings.get('layout.' + source_clip.lower(), {}).get('tileaxis', layout.get('tileaxis', 'none')).lower()
		if name == 'Spike':
			axis = 'horizontal' if source_clip.endswith(('_up', '_down')) or source_clip in {'up', 'down'} else 'vertical'
		if bar_span or name == 'Platform':
			span = bar_span if bar_span else 7
			start, end = (bar_start, bar_end) if bar_span else [
				int(settings.get('layout.' + source_clip.lower(), {}).get(key, layout.get(key, '0')))
				for key in ('startlength', 'endlength')]
			positions = tile_positions(width if axis == 'horizontal' else len(lines), span, start, end)
			if axis == 'horizontal':
				cells = [[target, y, glyph, fore, back] for target, source in enumerate(positions)
					for x, y, glyph, fore, back in cells if x == source]
				width = span
			else:
				cells = [[x, target, glyph, fore, back] for target, source in enumerate(positions)
					for x, y, glyph, fore, back in cells if y == source]
				lines = [None] * span
		span = PREVIEW_SPANS.get(name, 0)
		if span and axis == 'horizontal' and width:
			cells = [[x + offset, y, glyph, fore, back] for offset in range(0, span, width)
				for x, y, glyph, fore, back in cells if x + offset < span]
			width = span
		elif span and axis == 'vertical' and lines:
			cells = [[x, y + offset, glyph, fore, back] for offset in range(0, span, len(lines))
				for x, y, glyph, fore, back in cells if y + offset < span]
			lines = [None] * span
		frame = {'width': width, 'height': len(lines), 'cells': cells}
		if masks[index] is not None:
			frame['light'] = masks[index]
		rendered.append(frame)
	return {'clip': source_clip, 'sourceClip': source_clip, 'frames': rendered, 'start': default_frame,
		'seconds': float(animation.get('framedurationseconds', 0.2)),
		'mode': animation.get('mode', 'Loop').lower(),
		'animated': 'framedurationseconds' in animation or 'cellsperframe' in animation,
		'material': material_name}


rows = []
all_assets = set()
for category, names in categories:
	for name in names:
		folder = GLOBAL / 'Sprites' / Path(name)
		stem = folder.name
		settings = ini(folder / f'{stem}_settings.ini')
		layout = settings.get('layout', {})
		colors = settings.get('colors', {})
		empty = layout.get('emptychar', ' ')
		material_char = layout.get('materialchar')
		default_material = settings.get('physics', {}).get('defaultmaterial', '')
		clips = []
		for path in sorted(folder.rglob(f'{stem}_*_characters.txt')):
			clip = path.name[len(stem) + 1:-len('_characters.txt')]
			if clip in {'icon', 'fade', 'crumble', 'died'} or '_carried_' in clip:
				continue
			if path.stat().st_size == 0:
				continue
			if name == 'Light/Flashlight':
				if clip not in {'off_right', 'on_right', 'empty_right'}:
					continue
				clip = clip.removesuffix('_right')
			if name == 'Player' and path.parent.name not in {'Walk', 'Jump', 'Crawl', 'Hang', 'Clamber', 'Climb', 'Swim'}:
				continue
			if name == 'JetPack' and clip == 'default':
				for state in ('inactive', 'firing'):
					preview = folder / f'JetPack_{state}_carried_idle_characters.txt'
					if not preview.is_file() or preview.stat().st_size == 0:
						raise ValueError(f'JetPack {state} preview artwork is missing or empty')
					clips.append((state, preview))
				continue
			clips.append((clip, path))
		groups = {}
		for clip, path in clips:
			group = path.parent.name if name == 'Player' else stem
			groups.setdefault(group, []).append((clip, path))
		if name == 'Player':
			pose_order = ['Walk', 'Jump', 'Crawl', 'Hang', 'Clamber', 'Climb', 'Swim']
			groups = dict(sorted(groups.items(), key=lambda entry: (
				pose_order.index(entry[0]) if entry[0] in pose_order else len(pose_order), entry[0])))
		for group, group_clips in groups.items():
			if name == 'Player' or category == 'Creatures':
				direction_order = ['down', 'idle', 'up'] if name == 'Player' and group == 'Climb' else ['left', 'idle', 'right', 'down', 'up']
				def clip_order(entry):
					prefix, _, direction = entry[0].rpartition('_')
					return (prefix, direction_order.index(direction) if direction in direction_order else len(direction_order), entry[0])
				group_clips = sorted(group_clips, key=clip_order)
			else:
				def style_order(entry):
					clip = entry[0]
					for index, style in enumerate(('industrial', 'classical', 'ancient'), start=1):
						if clip == style or clip.startswith(style + '_'):
							return index
					return 0
				group_clips = sorted(group_clips, key=lambda entry: (
					style_order(entry),
					name in {'Light/Torch', 'Light/Flashlight', 'JetPack'} and entry[0] == 'empty',
					name == 'JetPack' and entry[0] != 'inactive',
					('bronze', 'silver', 'gold').index(entry[0]) if name == 'CompletionMedal' and entry[0] in ('bronze', 'silver', 'gold') else 0,
					# Light bar: each facing's off and on clips side by side.
					(('down', 'up', 'left', 'right').index(entry[0].partition('_')[2]), ('off', 'on').index(entry[0].partition('_')[0])) if name == 'Light/LightBar' else 0,
					entry[0]))
			variants = []
			for clip, path in group_clips:
				def render(path):
					return render_clip(path, settings, stem, name, layout, colors, empty, material_char, default_material)
				variant = {**render(path), 'clip': clip}
				if name == 'Light/Flashlight' and clip in {'off', 'on', 'empty'}:
					sequence = []
					for facing in ('left', 'idle', 'right'):
						source = folder / f'{stem}_{clip}_{facing}_characters.txt'
						if not source.is_file() or source.stat().st_size == 0:
							raise ValueError(f'{source}: required facing preview is missing or empty')
						facing_variant = render(source)
						for index, frame in enumerate(facing_variant['frames']):
							sequence.append({**frame, 'sourceClip': facing_variant['sourceClip'], 'sourceFrame': index,
								'seconds': facing_variant['seconds'] if facing_variant['animated'] else 1.0})
					variant.update(frames=sequence, start=0, animated=True, mode='pingpong',
						presentation='left-idle-right', sourceClip=None)
				rendered = variant['frames']
				if name in {'Door', 'Hatch'} and clip in {'default', 'ancient', 'industrial', 'classical'} and len(rendered) > 1:
					for state, frame in [('closed', rendered[0]), ('open', rendered[-1])]:
						variants.append({**variant, 'clip': clip + '_' + state, 'frames': [frame], 'start': 0, 'animated': False})
				else:
					variants.append(variant)
			rows.append({'category': category, 'asset': name, 'name': group if name == 'Player' else name,
				'variants': variants})
		all_assets.add(name)

found_assets = {str(p.parent.relative_to(GLOBAL / 'Sprites')).replace('\\', '/')
	for p in (GLOBAL / 'Sprites').rglob('*_settings.ini')}
if all_assets != found_assets:
	raise ValueError(f'Update categories: uncategorized assets={sorted(found_assets - all_assets)}, missing assets={sorted(all_assets - found_assets)}')
template = Path(__file__).with_name('sprite-library-template.htm').read_text(encoding='utf-8')
html = apply_font(template).replace('__DATE__', date_label()).replace('__SPRITES__', embed_json(rows))
output = GLOBAL / 'SpriteLibrary.htm'
output.write_text(apply_backdrops(html), encoding='utf-8')
print(f'Generated {output}: {len(all_assets)} assets, {len(rows)} rows, {sum(len(r["variants"]) for r in rows)} previews, {output.stat().st_size:,} bytes')
