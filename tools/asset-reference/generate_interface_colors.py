import re

from reference_page import read_ini, write_page

settings = read_ini('InterfaceColors.ini')
defaults = settings.get('Defaults', {})
default_theme = defaults.get('Foreground', 'Green')
background = defaults.get('Background', '#000000')


def color(value):
	if not re.fullmatch(r'#[0-9A-Fa-f]{6}', value):
		raise ValueError(f'Expected a six-digit interface hex color, got {value!r}')
	return value.upper()


themes = []
for name in dict.fromkeys([*[section for section in settings if section != 'Defaults'], 'Green', 'Amber', 'Red', 'Blue', 'White', default_theme]):
	values = settings.get(name, {})
	themes.append({'name': name, **{tint.lower(): color(values.get(name + tint, '#00ff00')) for tint in ['Dark', 'Normal', 'Light']}})
write_page('interface-colors-template.htm', 'InterfaceColors.htm',
	{'themes': themes, 'defaultTheme': default_theme, 'background': color(background), 'glowStepSeconds': 0.2})
print(f'Embedded {len(themes)} themes; default {default_theme} on {background}.')
