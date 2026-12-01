from reference_page import GLOBAL, read_frames, read_ini, write_page


palette = {code.lower(): color for code, color in read_ini('ColorPalette.ini')['Colors'].items()}
interface = read_ini('InterfaceColors.ini')
theme = interface['Defaults']['Foreground']
fallback = interface[theme][theme + 'Normal']


def resolve(code, default=None):
	if not code:
		return default
	if code.lower() == 'none':
		return None
	return palette[code.lower()]


materials = []
for name, properties in read_ini('MaterialLibrary.ini').items():
	character = properties.get('Character')
	if character is not None:
		character = character.strip('\"\'')
		if len(character) != 1:
			raise ValueError(f'{name}: expected one material character')
	fore = resolve(properties.get('ForegroundColor'), fallback)
	back = resolve(properties.get('BackgroundColor'))
	variants = []
	if character is not None:
		for orientation, width, height in [('Horizontal', 12, 2 if name == 'Water' else 1), ('Vertical', 2, 6)]:
			cells = []
			for y in range(height):
				for x in range(width):
					interior = name == 'Water' and (y > 0 if orientation == 'Horizontal' else x > 0)
					cells.append([x, y, ' ' if interior else character, fore, back])
			variants.append({'name': orientation, 'width': width, 'height': height, 'frames': [cells], 'seconds': 1})
			if name == 'Water':
				clip = 'still' if orientation == 'Horizontal' else 'vertical_down'
				stem = GLOBAL / 'Sprites' / 'WaterSurface' / f'WaterSurface_{clip}'
				characters = read_frames(stem.with_name(stem.name + '_characters.txt'))
				foregrounds = read_frames(stem.with_name(stem.name + '_foregroundcolors.txt'))
				backgrounds = read_frames(stem.with_name(stem.name + '_backgroundcolors.txt'))
				settings = read_ini(r'Sprites\WaterSurface\WaterSurface_settings.ini')
				animation = {**settings['Animation'], **settings.get('Animation.' + clip, {})}
				rendered = []
				for index, frame in enumerate(characters):
					cells = []
					for y in range(height):
						for x in range(width):
							interior = y > 0 if orientation == 'Horizontal' else x > 0
							if interior:
								cells.append([x, y, ' ', fore, back])
							else:
								sy = y % len(frame)
								sx = x % len(frame[sy])
								cells.append([x, y, frame[sy][sx], resolve(foregrounds[index][sy][sx]), resolve(backgrounds[index][sy][sx])])
					rendered.append(cells)
				variants[-1].update(frames=rendered, seconds=float(animation['FrameDurationSeconds']), clip=clip)
	materials.append({'name': name, 'properties': properties, 'variants': variants})

write_page('material-library-template.htm', 'MaterialLibrary.htm', materials)
