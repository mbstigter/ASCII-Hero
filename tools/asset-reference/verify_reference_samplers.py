import base64
import json
from pathlib import Path
import re

from playwright.sync_api import sync_playwright
from reference_page import GLOBAL, read_ini

sound_settings = read_ini('SoundLibrary.ini')
open_ring = sound_settings['GearRingOpenWoosh']
close_ring = sound_settings['GearRingCloseWoosh']
assert open_ring['StartFreq'] == close_ring['EndFreq'] and open_ring['EndFreq'] == close_ring['StartFreq']
assert {k: v for k, v in open_ring.items() if k not in ('StartFreq', 'EndFreq')} == {k: v for k, v in close_ring.items() if k not in ('StartFreq', 'EndFreq')}
assert float(open_ring['Volume']) == 0.05
screen_sounds = [sound_settings[name] for name in ['WorldCompleteWoosh', 'GameOverWoosh', 'ConfirmExitWoosh']]
assert len({tuple(sorted((k, v) for k, v in sound.items() if k not in ('StartFreq', 'EndFreq', 'Attack'))) for sound in screen_sounds}) == 1
assert float(screen_sounds[0]['EndFreq']) > float(screen_sounds[0]['StartFreq'])
assert float(screen_sounds[1]['EndFreq']) < float(screen_sounds[1]['StartFreq'])
assert float(screen_sounds[2]['Attack']) < min(float(sound['Attack']) for sound in screen_sounds[:2])
for prefix in ['Player', 'Hazard']:
	hurt, kill = sound_settings[prefix + 'Hurt'], sound_settings[prefix + 'Kill']
	assert hurt['Wave'] == kill['Wave']
	assert float(kill['Duration']) > float(hurt['Duration']) and float(kill['Volume']) > float(hurt['Volume'])
	assert float(kill['EndFreq']) < float(hurt['EndFreq'])
assert float(sound_settings['PortalArrivedWoosh']['Duration']) == float(sound_settings['PortalEnteredWoosh']['Duration']) == 0.55
interface_settings = read_ini('InterfaceColors.ini')
font_bytes = (GLOBAL.parents[1] / 'fonts' / 'WebPlus_IBM_VGA_8x16.woff').read_bytes()
for filename in ['SpriteLibrary.htm', 'MaterialLibrary.htm', 'ColorPalette.htm', 'SoundLibrary.htm', 'InterfaceColors.htm']:
	html = (GLOBAL / filename).read_text(encoding='utf-8')
	embedded = re.findall(r'url\(data:font/woff;base64,([A-Za-z0-9+/=]+)\)', html)
	assert len(embedded) == 1, filename
	assert base64.b64decode(embedded[0]) == font_bytes, filename
	assert not re.search(r'(?:src|href)=["\'](?:https?:|\.\./)', html), filename
sound_html = (GLOBAL / 'SoundLibrary.htm').read_text(encoding='utf-8')
audio_source = (GLOBAL.parents[1] / 'js' / 'audio.js').read_text(encoding='utf-8-sig')
assert re.sub(r'\bexport function\b', 'function', audio_source) in sound_html

AUDIO_PROBE = '''(() => {
	const Native = window.AudioContext;
	window.audioProbe = { contexts: [], oscillators: [], buffers: [], filters: [], ramps: [] };
	const ramp = AudioParam.prototype.exponentialRampToValueAtTime;
	AudioParam.prototype.exponentialRampToValueAtTime = function(value, time) {
		window.audioProbe.ramps.push(value);
		return ramp.call(this, value, time);
	};
	window.AudioContext = class extends Native {
		constructor(...args) { super(...args); window.audioProbe.contexts.push(this); }
		createGain() {
			const gain = super.createGain();
			if (!this.probeMaster) {
				this.probeMaster = gain;
				this.probeAnalyser = super.createAnalyser();
				gain.connect(this.probeAnalyser);
			}
			return gain;
		}
		createOscillator() { const n = super.createOscillator(); window.audioProbe.oscillators.push(n); return n; }
		createBufferSource() { const n = super.createBufferSource(); window.audioProbe.buffers.push(n); return n; }
		createBiquadFilter() { const n = super.createBiquadFilter(); window.audioProbe.filters.push(n); return n; }
	};
})();'''

with sync_playwright() as p:
	browser = p.chromium.launch(channel='msedge', headless=True)
	context = browser.new_context(viewport={'width': 1500, 'height': 1100}, offline=True)
	context.add_init_script(AUDIO_PROBE)
	page = context.new_page()
	errors = []
	page.on('pageerror', lambda error: errors.append(str(error)))
	page.goto((GLOBAL / 'SoundLibrary.htm').as_uri())
	page.wait_for_selector('html[data-ready="true"]')
	definitions = json.loads(page.locator('#sound-data').text_content())
	assert {s['name'] for s in definitions['sounds']} == set(sound_settings)
	assert page.locator('.sound-card').count() == len(sound_settings)
	assert page.evaluate('audioProbe.contexts.length') == 0, 'Audio must not autoplay.'
	for sound in definitions['sounds']:
		source = sound_settings[sound['name']]
		assert sound['wave'] == source['Wave'].lower()
		for field, key in [('startFrequency', 'StartFreq'), ('endFrequency', 'EndFreq'), ('durationSeconds', 'Duration'), ('volume', 'Volume'), ('attackSeconds', 'Attack'), ('vibratoHz', 'Vibrato')]:
			fallback = float(source['StartFreq']) if key == 'EndFreq' else 0
			assert sound[field] == float(source.get(key, fallback)), (sound['name'], key)
	game = read_ini('Settings.ini')['Sound']
	assert definitions['masterVolume'] == float(game['MasterVolume'])
	page.locator('#search').fill('noise')
	assert page.locator('.sound-card:visible').count() == sum(s['wave'] == 'noise' or 'noise' in s['name'].lower() or 'noise' in s['category'].lower() for s in definitions['sounds'])
	page.locator('#search').fill('no-such-sound-123')
	assert page.locator('#empty').is_visible()
	page.locator('#search').fill('')
	categories = list(dict.fromkeys(sound['category'] for sound in definitions['sounds']))
	assert categories == ['Player movement', 'Picking up goodies', 'Picking up gear', 'Dropping gear', 'Using gear', 'Switches, gates, devices', 'Progress', 'Damage and hazards', 'Interface']
	sound_categories = {sound['name']: sound['category'] for sound in definitions['sounds']}
	for name in ['CannotEquip', 'ThrowableUse', 'ThrowableHit']:
		assert sound_categories[name] == 'Using gear'
	for name in ['PortalEnteredWoosh', 'PortalArrivedWoosh']:
		assert sound_categories[name] == 'Switches, gates, devices'
	for name in ['MenuMove', 'MenuSelect', 'WorldCompleteWoosh', 'GameOverWoosh', 'ConfirmExitWoosh', 'GearRingOpenWoosh', 'GearRingCloseWoosh']:
		assert sound_categories[name] == 'Interface'
	assert page.locator('#categories button').all_text_contents() == ['All', *categories]
	for category in categories:
		button = page.locator('#categories').get_by_role('button', name=category, exact=True)
		button.click()
		assert button.get_attribute('aria-pressed') == 'true'
		assert page.locator('.sound-card:visible').count() == sum(s['category'] == category for s in definitions['sounds'])
		assert page.locator('#library section:visible h2').all_text_contents() == [category]
	page.locator('#search').fill('no-such-sound-123')
	assert page.locator('#empty').is_visible()
	page.locator('#search').fill('')
	page.locator('#categories').get_by_role('button', name='All', exact=True).click()
	assert page.locator('.sound-card:visible').count() == len(definitions['sounds'])
	page.get_by_role('button', name='Edit HealthPickup', exact=True).click()
	page.locator('#durationSeconds').fill('2')
	page.locator('#volume').fill('0.4')
	page.locator('#wave').select_option('sine')
	page.locator('#startFrequency').fill('440')
	page.locator('#endFrequency').fill('880')
	page.locator('#level').fill('25')
	page.get_by_role('button', name='Play edited preview', exact=True).click()
	page.wait_for_function("document.getElementById('status').textContent === 'Playing: HealthPickup'")
	assert page.evaluate('Math.abs(audioProbe.contexts.at(-1).probeMaster.gain.value - ' + str(definitions['masterVolume'] * 0.25) + ') < 0.00001')
	assert page.evaluate("audioProbe.oscillators.some(n => n.type === 'sine')")
	assert page.evaluate('audioProbe.ramps.includes(880)')
	if definitions['masterVolume'] > 0:
		page.wait_for_function('''() => {
			const ctx = audioProbe.contexts.at(-1);
			const samples = new Float32Array(ctx.probeAnalyser.fftSize);
			ctx.probeAnalyser.getFloatTimeDomainData(samples);
			return samples.some(value => Math.abs(value) > 0.00001);
		}''')
	page.locator('#stop').click()
	page.wait_for_function("audioProbe.contexts.every(ctx => ctx.state === 'closed')")
	assert page.locator('#status').inner_text() == 'Stopped'
	page.locator('#reset').click()
	assert float(page.locator('#durationSeconds').input_value()) == float(sound_settings['HealthPickup']['Duration'])
	page.locator('#durationSeconds').fill('0')
	assert not page.locator('#sound-form').evaluate('(form) => form.checkValidity()')
	page.locator('#reset').click()
	page.get_by_role('button', name='Play JetPackBurn', exact=True).click()
	page.wait_for_function('audioProbe.buffers.length > 0')
	assert page.evaluate("audioProbe.filters.some(filter => filter.type === 'bandpass')")
	page.locator('#stop').click()
	page.locator('#level').fill('0')
	page.get_by_role('button', name='Play HealthPickup', exact=True).click()
	page.wait_for_function("document.getElementById('status').textContent.startsWith('Silent')")
	assert page.locator('#error').is_hidden()
	page.set_viewport_size({'width': 390, 'height': 844})
	assert page.evaluate('document.documentElement.scrollWidth <= innerWidth')

	page.goto((GLOBAL / 'InterfaceColors.htm').as_uri())
	page.wait_for_selector('html[data-ready="true"]')
	colors = json.loads(page.locator('#interface-data').text_content())
	assert colors['defaultTheme'] == interface_settings['Defaults']['Foreground']
	assert colors['background'] == interface_settings['Defaults']['Background'].upper()
	assert page.locator('.theme-row').count() == len(colors['themes'])
	assert page.locator('.swatch').count() == len(colors['themes']) * 3
	for theme in colors['themes']:
		for tint in ['dark', 'normal', 'light']:
			source = interface_settings[theme['name']][theme['name'] + tint.title()].upper()
			assert theme[tint] == source
			swatch = page.locator(f'.swatch[data-theme="{theme["name"]}"][data-tint="{tint}"]')
			assert swatch.locator('.hex').inner_text() == source
			rgb = 'rgb(' + ', '.join(str(int(source[i:i + 2], 16)) for i in [1, 3, 5]) + ')'
			assert swatch.locator('.color-block').evaluate('(e) => getComputedStyle(e).backgroundColor') == rgb
	assert page.locator('#theme').input_value() == colors['defaultTheme']
	assert page.locator('#menu').evaluate('c => [c.width, c.height]') == [544, 384]
	menu = page.evaluate('''() => {
		const original = drawCanvas;
		let result;
		drawCanvas = (id, rows, boxes, theme) => {
			if (id === 'menu') result = { rows, boxes };
			original(id, rows, boxes, theme);
		};
		try { draw(); } finally { drawCanvas = original; }
		return result;
	}''')
	assert [row[0] for row in menu['rows'][:3]] == ['ASCII Hero', 'SELECT WORLD', '> Ancient ruins']
	assert len(menu['rows']) == 4 and menu['rows'][3][0].startswith('Loading ')
	assert menu['boxes'][0][3] == 12
	before = page.locator('#menu').evaluate('(c) => c.toDataURL()')
	page.get_by_role('button', name='Preview Blue', exact=True).click()
	assert page.locator('#theme').input_value() == 'Blue'
	assert page.locator('#menu').get_attribute('data-theme') == 'Blue'
	assert page.locator('#menu').evaluate('(c) => c.toDataURL()') != before
	for theme in ['Green', 'Amber', 'Red']:
		page.locator('#message').select_option(theme)
		assert page.locator('#message-preview').get_attribute('data-theme') == theme
		normal = interface_settings[theme][theme + 'Normal']
		expected = [int(normal[i:i + 2], 16) for i in [1, 3, 5]]
		assert page.locator('#message-preview').evaluate('''(canvas, rgb) => {
			const pixels = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data;
			for (let i = 0; i < pixels.length; i += 4) {
				if (pixels[i] === rgb[0] && pixels[i + 1] === rgb[1] && pixels[i + 2] === rgb[2]) return true;
			}
			return false;
		}''', expected)
	page.locator('#animate').check()
	for tint in ['dark', 'normal', 'light']:
		page.wait_for_function("tint => document.getElementById('message-preview').dataset.borderTint === tint", arg=tint)
	page.locator('#reset').click()
	assert not page.locator('#animate').is_checked()
	assert page.locator('#theme').input_value() == colors['defaultTheme']
	assert page.locator('#message-preview').get_attribute('data-border-tint') == 'normal'
	assert page.locator('#error').is_hidden()
	assert page.evaluate('document.documentElement.scrollWidth <= innerWidth')
	page.emulate_media(reduced_motion='reduce')
	assert not page.locator('#animate').is_checked()
	assert not errors, errors
	print(f'PASS: {len(sound_settings)} source-matched sounds, actual Web Audio output, pitch ramps, noise filtering, master/preview gain, stop, reset, invalid inputs and search; {len(colors["themes"])} exact UI themes, canvas colors, selection, fixed messages and glow. All five fonts byte-match the bundled font; offline mobile checks pass.')
	context.close()
	browser.close()
