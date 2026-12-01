import math
import re

from reference_page import GLOBAL, read_ini, write_page

settings = read_ini('SoundLibrary.ini')
groups = {}
category = 'Other sounds'
for line in (GLOBAL / 'SoundLibrary.ini').read_text(encoding='utf-8-sig').splitlines():
	heading = re.fullmatch(r';\s*---\s*(.*?)\s*---\s*', line)
	section = re.fullmatch(r'\s*\[([^]]+)\]\s*', line)
	if heading:
		category = re.sub(r'\s*\([^)]*\)', '', heading[1]).strip()
		if not category:
			raise ValueError(f'Empty sound category: {heading[1]}')
	if section:
		groups[section[1]] = category

sounds = []
for name, values in settings.items():
	def number(key, default=None, minimum=0, maximum=None):
		value = float(values[key]) if key in values else default
		if value is None or not math.isfinite(value) or value < minimum or (maximum is not None and value > maximum):
			raise ValueError(f'Sound {name}: invalid {key}={value}')
		return value

	wave = values.get('Wave', '').lower()
	if wave not in {'square', 'triangle', 'sawtooth', 'sine', 'noise'}:
		raise ValueError(f'Sound {name}: unknown waveform {wave!r}')
	start = number('StartFreq', minimum=1)
	sounds.append({
		'name': name, 'category': groups[name], 'wave': wave,
		'startFrequency': start, 'endFrequency': number('EndFreq', default=start, minimum=1),
		'durationSeconds': number('Duration'), 'volume': number('Volume', maximum=1),
		'attackSeconds': number('Attack', default=0), 'vibratoHz': number('Vibrato', default=0),
	})
if not sounds:
	raise ValueError('SoundLibrary.ini contains no sounds.')
game_sound = read_ini('Settings.ini').get('Sound', {})
master = float(game_sound.get('MasterVolume', 1))
if not math.isfinite(master) or not 0 <= master <= 1:
	raise ValueError('Settings.ini Sound.MasterVolume must be between 0 and 1.')
source = (GLOBAL.parents[1] / 'js' / 'audio.js').read_text(encoding='utf-8-sig')
source = re.sub(r'\bexport function\b', 'function', source)
if re.search(r'\b(?:export|import)\s', source):
	raise ValueError('audio.js module structure changed; update the sampler wrapper.')
if '</script' in source.lower():
	raise ValueError('audio.js cannot be embedded safely in an HTML script.')
write_page('sound-library-template.htm', 'SoundLibrary.htm',
	{'sounds': sounds, 'masterVolume': master, 'enabled': game_sound.get('Enabled', 'true').lower() == 'true'},
	__AUDIO_SOURCE__=source)
print(f'Embedded {len(sounds)} sounds and the current game audio.js synthesis.')
