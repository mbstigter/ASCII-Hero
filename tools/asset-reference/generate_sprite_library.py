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
	('Creatures', ['Snake', 'Bird/Cardinal', 'Bird/Lovebird', 'Bird/Silvereye',
		'Fish/Bluetang', 'Fish/Emerald', 'Fish/Goldfish', 'Fish/Piranha',
		'Insect/BlackAnt', 'Insect/FireAnt', 'Insect/Killerbee']),
	('Plants & foliage', ['Plant', 'Flower', 'Grass', 'WallPlant']),
	('Traps & weapons', ['Spike', 'Chainsaw', 'Laser']),
	('Switches, gates, devices', ['Button', 'Lever', 'Door', 'Hatch', 'Portal', 'Fan', 'Conveyor', 'Light', 'Light/WallLamp']),
	('Pickups & equipment', ['Diamond', 'Ring', 'Key', 'HealthPack', 'Light/Torch', 'JetPack', 'JetFuel', 'LampOil']),
	('Building blocks', ['Floor', 'Wall', 'Column', 'ColumnBase', 'ColumnCapital',
		'AnchorHorizontal', 'AnchorVertical', 'Ornament']),
	('Climbables & movables', ['Ladder', 'Pipe', 'Rope', 'Vine', 'Crate', 'Ball', 'Rock']),
	('Scenery & markers', ['WaterSurface', 'Checkpoint', 'WorldEnd']),
]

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
			if name == 'Player' and (path.parent == folder or path.parent.name in {'JetPack', 'Torch'}):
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
				group_clips = sorted(group_clips, key=lambda entry: (
					0 if entry[0] == 'default' or entry[0].startswith('default_') or (name == 'JetPack' and entry[0] == 'inactive') else
					2 if entry[0] == 'ancient' or entry[0].startswith('ancient_') or (name == 'JetPack' and entry[0] == 'empty') else 1,
					name == 'Light/Torch' and entry[0] == 'empty', entry[0]))
			variants = []
			for clip, path in group_clips:
				clip_material = settings.get('physics.' + clip.lower(), {}).get('defaultmaterial')
				material_name = clip_material if clip_material is not None else default_material
				# The ancient gate/pipe kit is placed as sandstone in the shipped world.
				if clip_material is None and stem in {'Door', 'Hatch', 'Pipe'} and clip.startswith('ancient'):
					material_name = 'AncientStone'
				material = materials.get(material_name.lower(), {})
				char_frames = frames(path)
				fore_frames = frames(path.with_name(path.name.replace('_characters', '_foregroundcolors')))
				back_frames = frames(path.with_name(path.name.replace('_characters', '_backgroundcolors')))
				source_clip = path.name[len(stem) + 1:-len('_characters.txt')]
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
					axis = settings.get('layout.' + clip.lower(), {}).get('tileaxis', layout.get('tileaxis', 'none')).lower()
					if name == 'Spike':
						axis = 'horizontal' if clip.endswith(('_up', '_down')) or clip in {'up', 'down'} else 'vertical'
					if name in {'Pipe', 'Door', 'Hatch', 'Spike'} and axis in {'horizontal', 'vertical'}:
						span = 3 if name == 'Spike' else 8
						if axis == 'horizontal' and width:
							cells = [[x + offset, y, glyph, fore, back] for offset in range(0, span, width)
								for x, y, glyph, fore, back in cells if x + offset < span]
							width = span
						elif axis == 'vertical' and lines:
							cells = [[x, y + offset, glyph, fore, back] for offset in range(0, span, len(lines))
								for x, y, glyph, fore, back in cells if y + offset < span]
							lines = [None] * span
					rendered.append({'width': width, 'height': len(lines), 'cells': cells})
				variant = {'clip': clip, 'frames': rendered, 'start': default_frame,
					'seconds': float(animation.get('framedurationseconds', 0.2)),
					'mode': animation.get('mode', 'Loop').lower(),
					'animated': 'framedurationseconds' in animation or 'cellsperframe' in animation,
					'material': material_name}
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
