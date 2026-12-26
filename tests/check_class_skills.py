#!/usr/bin/env python3
"""Native class-skill checks in a disposable world; never writes the installed runtime/saves."""
import json
import hashlib
import os
from pathlib import Path
import shutil
import socket
import struct
import tempfile
import time
import threading
from contextlib import contextmanager
from check_britain import ROOT, SERVER, Session
from fists_claw_input import exercise as fists_claw_input

STAGE = ROOT / '.local/class-skills'
# Keep reference fixtures in STAGE while selecting an isolated candidate package.
PACKAGE = Path(os.environ.get('SANCTUARY_CLASS_SKILL_PACKAGE', str(STAGE)))


def drain_fixture_client(client):
    """Read ordinary server output while the fixture's real connection stays attached."""
    try:
        while client.recv(65536):
            pass
    except OSError:
        pass


@contextmanager
def fixture_connection(session,port):
    """Keep one fixture connected through its result, then await disposal."""
    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
        yield client
        client.shutdown(socket.SHUT_RDWR)
    session.expect(r'Client: 127\.0\.0\.1: Disconnected\. \[0 Online\]')


_last_snapshot = 0.0

def save_snapshot(session):
    # AutoArchive names backups to whole seconds. Keep rapid fixture saves
    # distinct without changing production archive policy or existing saves.
    global _last_snapshot
    remaining = 1.1 - (time.monotonic() - _last_snapshot)
    if remaining > 0:
        time.sleep(remaining)
    _last_snapshot = time.monotonic()
    # A parked damage fixture must remain unchanged between its own checks.
    session.send('plague-javelin-snapshot-check')
    assert session.expect(r'plague-javelin-snapshot-check: (passed|failed)').group(1) == 'passed'
    session.send('find-item-snapshot-check')
    assert session.expect(r'find-item-snapshot-check: (passed|failed)').group(1) == 'passed'
    session.send('save')
    session.expect(r'Writing world save snapshot done')


def check(connections_only=False):
    # The unconditional Vengeance probe and socketed-weapon fixtures need these
    # even when the optional complete named-item audit is not requested.
    os.environ.setdefault('SANCTUARY_PROJECT_ROOT', str(ROOT))
    if os.environ.get('SANCTUARY_FIRST_LOOP_AUDIT'):
        os.environ.setdefault('SANCTUARY_FIRST_LOOP_ROOT', str(ROOT))
        assert (Path(os.environ['SANCTUARY_FIRST_LOOP_ROOT']) / 'tools/reference/first-loop-cohort.json').is_file(), 'First-loop authoring cohort missing'
    logpath = PACKAGE / 'class-native-checks.log'
    with tempfile.TemporaryDirectory(prefix='sanctuary-class-skills-', dir='/dev/shm') as temp:
        folder = Path(temp)
        for entry in SERVER.iterdir():
            if entry.is_file() and entry.suffix in ('.dll', '.json', '.config'):
                shutil.copy2(entry, folder / entry.name)
        (folder / 'runtimes').symlink_to(SERVER / 'runtimes', target_is_directory=True)
        shutil.copytree(SERVER / 'Configuration', folder / 'Configuration')
        for name in ('Assemblies', 'Data'):
            (folder / name).mkdir()
            for entry in (SERVER / name).iterdir():
                if entry.name not in ('Sanctuary.Content.dll', 'Sanctuary.Integration.dll', 'UOContent.dll', 'Sanctuary', 'assemblies.json'):
                    (folder / name / entry.name).symlink_to(entry, target_is_directory=entry.is_dir())
        native = Path(os.environ.get('SANCTUARY_NATIVE_ROOT', str(ROOT))) / 'upstream/ModernUO/Distribution'
        shutil.copy2(native / 'ModernUO.dll', folder / 'ModernUO.dll')
        shutil.copy2(native / 'Server.dll', folder / 'Server.dll')
        shutil.copy2(native / 'Assemblies/UOContent.dll', folder / 'Assemblies/UOContent.dll')
        for name, rel in [('Sanctuary.Content.dll', 'content'), ('Sanctuary.Integration.dll', 'integration')]:
            (folder / 'Assemblies' / name).symlink_to(PACKAGE / rel / name)
        shutil.copytree(ROOT / 'data/Sanctuary', folder / 'Data/Sanctuary')
        shutil.copy2(STAGE / 'corpse-base-life-source-probe.json', folder / 'corpse-base-life-source-probe.json')
        for name in ['raven-components','raven-circle']:
            shutil.copy2(STAGE / (name+'-source-probe.json'),folder / (name+'-source-probe.json'))
        for name in ['armageddon-damage','armageddon-emitter','hurricane-damage','tornado-damage','tornado-path','tornado-area','volcano','volcano-damage','twister-damage','twister-impact','twister-path','fissure-damage','missile-footprints','molten-boulder-damage','molten-boulder-impact']:
            shutil.copy2(STAGE / (name+'-source-probe.json'),folder / (name+'-source-probe.json'))
        for name in ['death-sentry-ai','death-sentry-corpse-search','corpse-explosion','death-sentry-clock','necro-corpse-explosion','cyclone-armor']:
            shutil.copy2(STAGE / (name+'-source-probe.json'),folder / (name+'-source-probe.json'))
        for name in ['assassin-claw-rate','assassin-claw-sequence','fists-fire-conversion','fists-fire-builder','dragon-kick-damage','dragon-kick-packet']:
            shutil.copy2(STAGE / (name+'-source-probe.json'),folder / (name+'-source-probe.json'))
        shutil.copy2(ROOT / 'tools/reference/dragon-kick-damage-source-evidence.json',folder / 'dragon-kick-damage-source-evidence.json')
        shutil.copy2(STAGE / 'assassin-claw-modern-rate-probe.json',folder / 'assassin-claw-modern-rate-probe.json')
        for name in ['martial-lightning','thunder-damage','thunder-rate','missile-acceleration','martial-cold','ice-damage','ice-impact','ice-rate','phoenix-chain-init','phoenix-direction','phoenix-chaos','phoenix-damage','phoenix-meteor','phoenix-builder']:
            shutil.copy2(STAGE / (name+'-source-probe.json'),folder / (name+'-source-probe.json'))
        for name in ['cobra-strike','cobra-strike-composition','cobra-strike-builder']:
            shutil.copy2(STAGE / (name+'-source-probe.json'),folder / (name+'-source-probe.json'))
        shutil.copy2(STAGE / 'tiger-strike-source-probe.json',folder / 'tiger-strike-source-probe.json')
        shutil.copy2(ROOT / 'tools/reference/tiger-strike-source-evidence.json',folder / 'tiger-strike-source-evidence.json')
        shutil.copy2(STAGE / 'sentry-controller-source-probe.json', folder / 'sentry-controller-source-probe.json')
        for fixture in ['inferno-sentry-controller-source-probe.json','wake-of-inferno-damage-source-probe.json']:
            shutil.copy2(STAGE / fixture,folder / fixture)
        shutil.copy2(STAGE / 'lightning-sentry-damage-source-probe.json',folder / 'lightning-sentry-damage-source-probe.json')
        for part in ['clock','damage','factory']:
            shutil.copy2(STAGE / ('wake-of-fire-'+part+'-source-probe.json'),folder / ('wake-of-fire-'+part+'-source-probe.json'))
        shutil.copy2(STAGE / 'sentry-aim-source-probe.json', folder / 'sentry-aim-source-probe.json')
        shutil.copy2(STAGE / 'sentry-emergence-source-probe.json', folder / 'sentry-emergence-source-probe.json')
        shutil.copy2(STAGE / 'sentry-unit-path-source-probe.json', folder / 'sentry-unit-path-source-probe.json')
        shutil.copy2(STAGE / 'blade-fury-channel-source-probe.json', folder / 'blade-fury-channel-source-probe.json')
        for fixture in ['blade-fury-resource','blade-fury-timing','blade-fury-release','blade-fury-sequence']:
            shutil.copy2(STAGE / (fixture+'-source-probe.json'),folder / (fixture+'-source-probe.json'))
        shutil.copy2(STAGE / 'blade-fury-damage-source-probe.json', folder / 'blade-fury-damage-source-probe.json')
        for fixture in ['sentry-target','charged-bolt-path']:
            shutil.copy2(STAGE / (fixture+'-source-probe.json'),folder / (fixture+'-source-probe.json'))
        shutil.copy2(STAGE / 'blade-spawn-source-probe.json', folder / 'blade-spawn-source-probe.json')
        # Generated by the pinned, compiled source probe; compare actual C# geometry.
        shutil.copy2(STAGE / 'leap-source-probe.json', folder / 'leap-source-probe.json')
        shutil.copy2(STAGE / 'leap-collision-source-probe.json', folder / 'leap-collision-source-probe.json')
        shutil.copy2(STAGE / 'fan-source-probe.json', folder / 'fan-source-probe.json')
        shutil.copy2(STAGE / 'bow-projectile-source-probe.json', folder / 'bow-projectile-source-probe.json')
        shutil.copy2(STAGE / 'weapon-missile-impact-probe.json', folder / 'weapon-missile-impact-probe.json')
        shutil.copy2(STAGE / 'magic-arrow-source-probe.json', folder / 'magic-arrow-source-probe.json')
        shutil.copy2(STAGE / 'elemental-arrow-source-probe.json', folder / 'elemental-arrow-source-probe.json')
        shutil.copy2(STAGE / 'cold-state-source-probe.json', folder / 'cold-state-source-probe.json')
        shutil.copy2(STAGE / 'cold-arrow-creator-source-probe.json', folder / 'cold-arrow-creator-source-probe.json')
        shutil.copy2(STAGE / 'exploding-arrow-damage-source-probe.json', folder / 'exploding-arrow-damage-source-probe.json')
        shutil.copy2(STAGE / 'freeze-state-source-probe.json', folder / 'freeze-state-source-probe.json')
        shutil.copy2(STAGE / 'ice-arrow-creator-source-probe.json', folder / 'ice-arrow-creator-source-probe.json')
        shutil.copy2(STAGE / 'guided-arrow-source-probe.json', folder / 'guided-arrow-source-probe.json')
        shutil.copy2(STAGE / 'freezing-arrow-damage-source-probe.json', folder / 'freezing-arrow-damage-source-probe.json')
        shutil.copy2(STAGE / 'freezing-arrow-callback-source-probe.json', folder / 'freezing-arrow-callback-source-probe.json')
        shutil.copy2(STAGE / 'immolation-arrow-source-probe.json', folder / 'immolation-arrow-source-probe.json')
        shutil.copy2(STAGE / 'immolation-routing-source-probe.json', folder / 'immolation-routing-source-probe.json')
        shutil.copy2(STAGE / 'immolation-damage-source-probe.json', folder / 'immolation-damage-source-probe.json')
        shutil.copy2(STAGE / 'immolation-field-source-probe.json', folder / 'immolation-field-source-probe.json')
        shutil.copy2(STAGE / 'throwing-quantity-source-probe.json', folder / 'throwing-quantity-source-probe.json')
        shutil.copy2(STAGE / 'poison-state-source-probe.json', folder / 'poison-state-source-probe.json')
        shutil.copy2(STAGE / 'poison-mitigation-source-probe.json', folder / 'poison-mitigation-source-probe.json')
        shutil.copy2(STAGE / 'poison-contact-source-probe.json', folder / 'poison-contact-source-probe.json')
        shutil.copy2(STAGE / 'lightning-fury-source-probe.json', folder / 'lightning-fury-source-probe.json')
        shutil.copy2(STAGE / 'plague-javelin-source-probe.json', folder / 'plague-javelin-source-probe.json')
        shutil.copy2(STAGE / 'lightning-bolt-source-probe.json', folder / 'lightning-bolt-source-probe.json')
        shutil.copy2(STAGE / 'poison-javelin-damage-source-probe.json', folder / 'poison-javelin-damage-source-probe.json')
        shutil.copy2(STAGE / 'strafe-source-probe.json', folder / 'strafe-source-probe.json')
        shutil.copy2(STAGE / 'strafe-timing-source-probe.json', folder / 'strafe-timing-source-probe.json')
        shutil.copy2(STAGE / 'magic-arrow-action-source-probe.json', folder / 'magic-arrow-action-source-probe.json')
        shutil.copy2(STAGE / 'bow-launch-source-probe.json', folder / 'bow-launch-source-probe.json')
        shutil.copy2(STAGE / 'amazon-penetrate-source-probe.json', folder / 'amazon-penetrate-source-probe.json')
        shutil.copy2(STAGE / 'amazon-pierce-source-probe.json', folder / 'amazon-pierce-source-probe.json')
        shutil.copy2(STAGE / 'weapon-leech-source-probe.json', folder / 'weapon-leech-source-probe.json')
        shutil.copy2(STAGE / 'weapon-crushing-source-probe.json', folder / 'weapon-crushing-source-probe.json')
        shutil.copy2(STAGE / 'life-tap-source-probe.json', folder / 'life-tap-source-probe.json')
        shutil.copy2(STAGE / 'inner-sight-source-probe.json', folder / 'inner-sight-source-probe.json')
        shutil.copy2(STAGE / 'decoy-source-probe.json', folder / 'decoy-source-probe.json')
        shutil.copy2(STAGE / 'jab-source-probe.json', folder / 'jab-source-probe.json')
        shutil.copy2(STAGE / 'valkyrie-creation-source-probe.json', folder / 'valkyrie-creation-source-probe.json')
        shutil.copy2(STAGE / 'blade-sentinel-damage-source-probe.json', folder / 'blade-sentinel-damage-source-probe.json')
        shutil.copy2(STAGE / 'wall-follow-source-probe.json', folder / 'wall-follow-source-probe.json')
        shutil.copy2(STAGE / 'actor-motion-source-probe.json', folder / 'actor-motion-source-probe.json')
        shutil.copy2(STAGE / 'actor-path-source-probe.json', folder / 'actor-path-source-probe.json')
        shutil.copy2(STAGE / 'blade-sentinel-source-probe.json', folder / 'blade-sentinel-source-probe.json')
        shutil.copy2(STAGE / 'blade-mode-source-probe.json', folder / 'blade-mode-source-probe.json')
        shutil.copy2(STAGE / 'toward-path-source-probe.json', folder / 'toward-path-source-probe.json')
        shutil.copy2(STAGE / 'toward-motion-source-probe.json', folder / 'toward-motion-source-probe.json')
        shutil.copy2(STAGE / 'blade-clock-source-probe.json', folder / 'blade-clock-source-probe.json')
        shutil.copy2(STAGE / 'blade-sentinel-hit-source-probe.json', folder / 'blade-sentinel-hit-source-probe.json')
        shutil.copy2(STAGE / 'nonplayer-leech-source-probe.json', folder / 'nonplayer-leech-source-probe.json')
        shutil.copy2(STAGE / 'assassin-trap-attack-source-probe.json', folder / 'assassin-trap-attack-source-probe.json')
        shutil.copy2(STAGE / 'valkyrie-affix-source-probe.json', folder / 'valkyrie-affix-source-probe.json')
        shutil.copy2(STAGE / 'valkyrie-equipment-source-probe.json', folder / 'valkyrie-equipment-source-probe.json')
        for fixture in ('power-strike-scalar-probe.json','power-strike-flow-probe.json','charged-strike-source-probe.json','weapon-sequence-rate-probe.json','impale-source-probe.json','fend-source-probe.json','amazon-dodge-source-probe.json','amazon-avoid-source-probe.json','amazon-evade-source-probe.json','slow-missiles-source-probe.json'):
            shutil.copy2(STAGE / fixture,folder / fixture)
        for fixture in ('barbarian-mastery-source-probe.json','throwing-projectile-source-probe.json'):
            shutil.copy2(STAGE / fixture,folder / fixture)
        shutil.copy2(STAGE / 'fade-curse-source-probe.json', folder / 'fade-curse-source-probe.json')
        shutil.copy2(STAGE / 'psychic-hammer-source-probe.json', folder / 'psychic-hammer-source-probe.json')
        shutil.copy2(STAGE / 'psychic-hammer-damage-source-probe.json', folder / 'psychic-hammer-damage-source-probe.json')
        shutil.copy2(STAGE / 'cloak-source-probe.json', folder / 'cloak-source-probe.json')
        shutil.copy2(STAGE / 'venom-damage-source-probe.json', folder / 'venom-damage-source-probe.json')
        shutil.copy2(STAGE / 'weapon-block-source-probe.json',folder / 'weapon-block-source-probe.json')
        shutil.copy2(STAGE / 'mind-blast-source-probe.json',folder / 'mind-blast-source-probe.json')
        shutil.copy2(STAGE / 'fire-blast-timing-source-probe.json',folder / 'fire-blast-timing-source-probe.json')
        shutil.copy2(STAGE / 'shock-web-source-probe.json',folder / 'shock-web-source-probe.json')
        shutil.copy2(STAGE / 'shock-web-damage-source-probe.json',folder / 'shock-web-damage-source-probe.json')
        shutil.copy2(STAGE / 'blade-shield-damage-source-probe.json',folder / 'blade-shield-damage-source-probe.json')
        for fixture in ['sentry-ai','sentry-sequence','sentry-damage','sentry-launch']:
            shutil.copy2(STAGE / (fixture+'-source-probe.json'),folder / (fixture+'-source-probe.json'))
        shutil.copy2(STAGE / 'dragon-tail-source-probe.json',folder / 'dragon-tail-source-probe.json')
        assemblies = json.loads((SERVER / 'Data/assemblies.json').read_text())
        for name in ('Sanctuary.Content.dll', 'Sanctuary.Integration.dll'):
            if name not in assemblies:
                assemblies.append(name)
        (folder / 'Data/assemblies.json').write_text(json.dumps(assemblies))
        configpath = folder / 'Configuration/modernuo.json'
        config = json.loads(configpath.read_text())
        with socket.socket() as reservation:
            reservation.bind(('127.0.0.1', 0)); port = reservation.getsockname()[1]
        with socket.socket(type=socket.SOCK_DGRAM) as reservation:
            reservation.bind(('127.0.0.1', 0)); ping_port = reservation.getsockname()[1]
        config['listeners'] = [f'127.0.0.1:{port}']
        config['settings'].update({'autosave.enabled':'False','pingServer.enabled':'True','pingServer.port':str(ping_port),
            'sanctuary.graveyard.enabled':'False','world.savePath':'Saves','crashGuard.restartServer':'False',
            'sanctuary.professions.enabled':'True'})
        configpath.write_text(json.dumps(config))
        # Bind the run to exact runtime data, source and candidate assemblies.
        def digest(path):
            return hashlib.sha256(path.read_bytes()).hexdigest()
        sources = [p for directory in ['src/Sanctuary.Content', 'shared', 'tests/Sanctuary.Integration']
                   for p in (ROOT / directory).glob('*.cs')] + [Path(__file__).resolve()]
        inventory = dict(sourceInputs={str(p.relative_to(ROOT)): digest(p) for p in sorted(sources)},
                         copiedData={str(p.relative_to(folder)): digest(p) for p in sorted((folder / 'Data/Sanctuary').rglob('*')) if p.is_file()},
                         artifacts={str(p.relative_to(folder)): digest(p) for p in [folder / 'ModernUO.dll', folder / 'Server.dll',
                                    folder / 'Assemblies/UOContent.dll', folder / 'Assemblies/Sanctuary.Content.dll', folder / 'Assemblies/Sanctuary.Integration.dll']})
        (PACKAGE / 'class-inputs.json').write_text(json.dumps(inventory, indent=2) + '\n')
        with logpath.open('w') as log:
            for boot in range(3):
                session = Session(folder, log)
                try:
                    ready=session.expect(r'create the owner account now\? \(y/n\):|Listening: 127.0.0.1:'+str(port))
                    if ready.group(0).startswith('create'):
                        session.send('n');session.expect(f'Listening: 127.0.0.1:{port}')
                    if connections_only:
                        # Exercise the actual older fixtures and saved worlds,
                        # including the formerly colliding Storm -> Whirlwind
                        # connection handoff, before the expensive full run.
                        for family in ('thunderstorm','whirlwind'):
                            command=family+('-check' if boot==0 else '-reload-check')
                            result=family+('-reload-result' if boot and family=='thunderstorm' else '-result')
                            with fixture_connection(session,port):
                                session.send(command)
                                assert session.expect(command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-5000:]
                                assert session.expect(result+r': (passed|failed)',timeout=30).group(1)=='passed',logpath.read_text()[-5000:]
                        session.send('save');session.expect(r'Writing world save snapshot done')
                        for name in ('thunderstorm-checks.json','whirlwind-fixtures.json'):
                            shutil.copy2(folder/name,PACKAGE/name)
                        session.send('shutdown');assert session.process.wait(timeout=20)==0
                        continue
                    if boot == 0:
                        for command in ['raven-stats-check', 'raven-flight-check']:
                            session.send(command)
                            assert session.expect(command + r': (passed|failed)', timeout=120).group(1) == 'passed', logpath.read_text()[-6000:]
                    for family in ['raven-body', 'raven-casting']:
                        command = family + ('-check' if boot == 0 else '-reload-check')
                        session.send(command)
                        assert session.expect(command + r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1', port), timeout=5) as client:
                        threading.Thread(target=drain_fixture_client, args=(client,), daemon=True).start()
                        session.send('raven-body-live-check')
                        assert session.expect(r'raven-body-live-check: (passed|failed)').group(1) == 'passed'
                        session.expect('raven-body-live: ready'); client.sendall(b'\x73\x00')
                        assert session.expect(r'raven-body-live-result: (passed|failed)', timeout=35).group(1) == 'passed', logpath.read_text()[-6000:]
                    for family in ['raven-right', 'raven-quick']:
                        with socket.create_connection(('127.0.0.1', port), timeout=5) as client:
                            threading.Thread(target=drain_fixture_client, args=(client,), daemon=True).start()
                            session.send(family + '-check')
                            assert session.expect(family + r'-check: (passed|failed)').group(1) == 'passed'
                            ready = session.expect(family + r': ready ability=(\d+) class=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                            ability, character, x, y, z = map(int, ready.groups())
                            if family == 'raven-right':
                                client.sendall(struct.pack('>BHHBBIBIHHb', 0xBF, 21, 0xF2, 7, 4, 1, ability, 0, x, y, z))
                            else:
                                client.sendall(struct.pack('>BHHBBIBBBIHHb', 0xBF, 23, 0xF7, 2, 4, 1, character, 7, ability, 0, x, y, z))
                            session.expect(family + ': windup')
                            if family == 'raven-right':
                                client.sendall(struct.pack('>BHHBBI', 0xBF, 11, 0xF2, 7, 5, 2))
                            assert session.expect(family + r'-result: (passed|failed)', timeout=10).group(1) == 'passed', logpath.read_text()[-6000:]
                    for name in ['armageddon','hurricane','tornado','volcano','twister','fissure','molten-boulder','firestorm','cyclone-armor','corpse-cast','death-explosion','death-control','corpse-base','inferno-sentry','lightning-sentry','missile-history','wake-fire-prepared','wake-fire-actor','kick-packet','phoenix-path','phoenix-builder','phoenix-release','ice-claw','ice-release','thunder-claw','thunder-release']:
                        command=name+('-check' if boot==0 else '-reload-check')
                        session.send(command)
                        assert session.expect(command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    for family in ['armageddon','hurricane','tornado','volcano']:
                        for live_input in [False,True]:
                            with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                                threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                                prefix=family+('-input' if live_input else '-live')
                                session.send(prefix+'-check');assert session.expect(prefix+r'-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                                ready=session.expect(prefix+r': ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                                ability,x,y,z=map(int,ready.groups())
                                if live_input:client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                                else:client.sendall(b'\x73\x00')
                                assert session.expect(prefix+r'-result: (passed|failed)',timeout=25).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('twister-live-check');assert session.expect(r'twister-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        session.expect(r'twister-live: ready ability=\d+ x=\d+ y=\d+ z=-?\d+');client.sendall(b'\x73\x00')
                        assert session.expect(r'twister-live-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('twister-input-check');assert session.expect(r'twister-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'twister-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)');ability,x,y,z=map(int,ready.groups())
                        client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'twister-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('fissure-live-check');assert session.expect(r'fissure-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        session.expect('fissure-live: ready');client.sendall(b'\x73\x00')
                        assert session.expect(r'fissure-live-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('fissure-input-check');assert session.expect(r'fissure-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'fissure-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)');ability,x,y,z=map(int,ready.groups())
                        client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'fissure-input-result: (passed|failed)',timeout=15).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('molten-boulder-input-check');assert session.expect(r'molten-boulder-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'molten-boulder-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)');ability,x,y,z=map(int,ready.groups())
                        client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'molten-boulder-input-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('firestorm-live-check');assert session.expect(r'firestorm-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'firestorm-live-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start()
                        session.send('firestorm-input-check');assert session.expect(r'firestorm-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'firestorm-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)');ability,x,y,z=map(int,ready.groups())
                        client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'firestorm-input-result: (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('cyclone-armor-input-check');assert session.expect(r'cyclone-armor-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'cyclone-armor-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)');ability,x,y,z=map(int,ready.groups())
                        client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'cyclone-armor-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('phoenix-natural-check')
                        assert session.expect(r'phoenix-natural-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ping_stop=threading.Event()
                        def ping_fixture():
                            while not ping_stop.wait(.2):
                                try:client.sendall(b'\x73\x00')
                                except OSError:return
                        ping_thread=threading.Thread(target=ping_fixture,daemon=True);ping_thread.start()
                        try:
                            assert session.expect(r'phoenix-natural-result: (passed|failed)',timeout=15).group(1)=='passed',logpath.read_text()[-6000:]
                        finally:
                            ping_stop.set();ping_thread.join(timeout=1)
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('ice-natural-check')
                        assert session.expect(r'ice-natural-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'ice-natural-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        fists_claw_input(session,client,logpath,prefix='phoenix-builder')
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        fists_claw_input(session,client,logpath,prefix='ice-claw')
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('thunder-natural-check')
                        assert session.expect(r'thunder-natural-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'thunder-natural-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        fists_claw_input(session,client,logpath,prefix='thunder-claw')
                    claws='fists-claw-check' if boot==0 else 'fists-claw-reload-check'
                    session.send(claws)
                    assert session.expect(claws+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        fists_claw_input(session,client,logpath)
                    fists='fists-fire-check' if boot==0 else 'fists-fire-reload-check'
                    session.send(fists)
                    assert session.expect(fists+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    kick='dragon-kick-check' if boot==0 else 'dragon-kick-reload-check'
                    session.send(kick)
                    assert session.expect(kick+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    tiger='tiger-strike-check' if boot==0 else 'tiger-strike-reload-check'
                    session.send(tiger)
                    assert session.expect(tiger+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('tiger-strike-input-check')
                        assert session.expect(r'tiger-strike-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'tiger-strike-input: ready ability=(\d+) target=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,target,x,y,z=map(int,ready.groups())
                        client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,target,x,y,z))
                        assert session.expect(r'tiger-strike-input-result: (passed|failed)',timeout=7).group(1)=='passed',logpath.read_text()[-6000:]
                    cobra='cobra-strike-check' if boot==0 else 'cobra-strike-reload-check'
                    session.send(cobra)
                    assert session.expect(cobra+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('cobra-strike-input-check')
                        assert session.expect(r'cobra-strike-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        for marker,seq in [('cobra-strike-input',1),('cobra-strike-input-finisher',2)]:
                            ready=session.expect(marker+r': ready ability=(\d+) target=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                            ability,target,x,y,z=map(int,ready.groups())
                            client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,seq,ability,target,x,y,z))
                        assert session.expect(r'cobra-strike-input-result: (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    quantity='throwing-quantity-check' if boot==0 else 'throwing-quantity-reload-check'
                    session.send(quantity)
                    assert session.expect(quantity+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    poison_duration='poison-duration-check' if boot==0 else 'poison-duration-reload-check'
                    session.send(poison_duration)
                    assert session.expect(poison_duration+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    poison_state='poison-state-check' if boot==0 else 'poison-state-reload-check'
                    session.send(poison_state)
                    assert session.expect(poison_state+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    session.send('poison-state-live-check')
                    assert session.expect(r'poison-state-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'poison-state-live-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    # Legacy v0..2 control rewrites every existing actor without a source clock.
                    # Create the new-format persistence fixture after that deliberate downgrade.
                    packet='poison-packet-check' if boot==0 else 'poison-packet-reload-check'
                    session.send(packet)
                    assert session.expect(packet+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    poison='poison-javelin-check' if boot==0 else 'poison-javelin-reload-check'
                    session.send(poison)
                    assert session.expect(poison+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('poison-javelin-input-check')
                        assert session.expect(r'poison-javelin-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'poison-javelin-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'poison-javelin-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    lightning='lightning-bolt-check' if boot==0 else 'lightning-bolt-reload-check'
                    session.send(lightning)
                    assert session.expect(lightning+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('lightning-bolt-input-check')
                        assert session.expect(r'lightning-bolt-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'lightning-bolt-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'lightning-bolt-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    plague='plague-javelin-check' if boot==0 else 'plague-javelin-reload-check'
                    session.send(plague)
                    assert session.expect(plague+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('plague-javelin-input-check')
                        assert session.expect(r'plague-javelin-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'plague-javelin-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'plague-javelin-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    fury='blade-fury-missile-check' if boot==0 else 'blade-fury-missile-reload-check'
                    session.send(fury)
                    assert session.expect(fury+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    session.send('blade-fury-missile-natural-check')
                    assert session.expect(r'blade-fury-missile-natural-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'blade-fury-missile-natural-result: (passed|failed)',timeout=5).group(1)=='passed',logpath.read_text()[-6000:]
                    sequence='blade-fury-sequence-check' if boot==0 else 'blade-fury-sequence-reload-check'
                    session.send(sequence)
                    assert session.expect(sequence+r': (passed|failed)',timeout=90).group(1)=='passed',logpath.read_text()[-6000:]
                    if boot>0:
                        session.send('blade-fury-mode-reload-check')
                        assert session.expect(r'blade-fury-mode-reload-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('blade-fury-mode-live-check')
                        assert session.expect(r'blade-fury-mode-live-check: (passed|failed)',timeout=10).group(1)=='passed',logpath.read_text()[-6000:]
                        client.sendall(bytes([0x73,0]))
                        assert session.expect(r'blade-fury-mode-live-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    release='blade-fury-release-check' if boot==0 else 'blade-fury-release-reload-check'
                    session.send(release)
                    assert session.expect(release+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    resource='blade-fury-resource-check' if boot==0 else 'blade-fury-resource-reload-check'
                    session.send(resource)
                    assert session.expect(resource+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    channel='blade-fury-channel-check' if boot==0 else 'blade-fury-channel-reload-check'
                    session.send(channel)
                    assert session.expect(channel+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    unitpath='sentry-unit-path-check' if boot==0 else 'sentry-unit-path-reload-check'
                    session.send(unitpath)
                    assert session.expect(unitpath+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    casting='sentry-cast-check' if boot==0 else 'sentry-cast-reload-check'
                    session.send(casting)
                    assert session.expect(casting+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    emergence='sentry-emergence-check' if boot==0 else 'sentry-emergence-reload-check'
                    session.send(emergence)
                    assert session.expect(emergence+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('sentry-emergence-live-check')
                        assert session.expect(r'sentry-emergence-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        client.sendall(bytes([0x73,0]))
                        assert session.expect(r'sentry-emergence-live-result: (passed|failed)',timeout=5).group(1)=='passed',logpath.read_text()[-6000:]
                    aim='sentry-aim-check' if boot==0 else 'sentry-aim-reload-check'
                    session.send(aim)
                    assert session.expect(aim+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    bolt='sentry-bolt-check' if boot==0 else 'sentry-bolt-reload-check'
                    session.send(bolt)
                    assert session.expect(bolt+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('sentry-bolt-live-check')
                        assert session.expect(r'sentry-bolt-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        client.sendall(bytes([0x73,0])) # Real ping satisfies the normal connecting-socket first-packet gate.
                        assert session.expect(r'sentry-bolt-live-result: (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('lightning-sentry-live-check')
                        assert session.expect(r'lightning-sentry-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        client.sendall(bytes([0x73,0]))
                        assert session.expect(r'lightning-sentry-live-result: (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as client:
                        threading.Thread(target=drain_fixture_client,args=(client,),daemon=True).start();time.sleep(.15)
                        session.send('inferno-sentry-live-check')
                        assert session.expect(r'inferno-sentry-live-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        client.sendall(bytes([0x73,0]))
                        assert session.expect(r'inferno-sentry-live-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                    target='sentry-target-check' if boot==0 else 'sentry-target-reload-check'
                    session.send(target)
                    assert session.expect(target+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    actor='sentry-actor-check' if boot==0 else 'sentry-actor-reload-check'
                    session.send(actor)
                    assert session.expect(actor+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    logout='assassin-trap-logout-check'
                    session.send(logout)
                    assert session.expect(logout+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    sentry='sentry-component-check' if boot==0 else 'sentry-component-reload-check'
                    session.send(sentry)
                    assert session.expect(sentry+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    shield='blade-shield-check' if boot==0 else 'blade-shield-reload-check'
                    session.send(shield)
                    assert session.expect(shield+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'blade-shield-result: (passed|failed)',timeout=5).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as shield_client:
                        threading.Thread(target=drain_fixture_client,args=(shield_client,),daemon=True).start()
                        time.sleep(.15);session.send('blade-shield-input-check')
                        assert session.expect(r'blade-shield-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'blade-shield-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups());shield_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'blade-shield-input-result: (passed|failed)',timeout=10).group(1)=='passed',logpath.read_text()[-6000:]
                    if boot:
                        session.send('blade-offline-reload-check')
                        assert session.expect(r'blade-offline-reload-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'blade-offline-reload-result: (passed|failed)',timeout=20).group(1)=='passed',logpath.read_text()[-6000:]
                    lifecycle='blade-lifecycle-check' if boot==0 else 'blade-lifecycle-reload-check'
                    session.send(lifecycle)
                    assert session.expect(lifecycle+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'blade-offline-result: (passed|failed)',timeout=20).group(1)=='passed',logpath.read_text()[-6000:]
                    spawn='blade-spawn-check' if boot==0 else 'blade-spawn-reload-check'
                    session.send(spawn)
                    assert session.expect(spawn+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    facet='summon-difficulty-check' if boot==0 else 'summon-difficulty-reload-check'
                    session.send(facet)
                    assert session.expect(facet+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    blade_missile='blade-missile-check' if boot==0 else 'blade-missile-reload-check'
                    session.send(blade_missile)
                    assert session.expect(blade_missile+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='blade-missile-result' if boot==0 else 'blade-missile-reload-result'
                    assert session.expect(marker+r': (passed|failed)',timeout=5).group(1)=='passed',logpath.read_text()[-6000:]
                    blade_controller='blade-controller-check' if boot==0 else 'blade-controller-reload-check'
                    session.send(blade_controller)
                    assert session.expect(blade_controller+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='blade-controller-result' if boot==0 else 'blade-controller-reload-result'
                    assert session.expect(marker+r': (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    blade_clock='blade-clock-check' if boot==0 else 'blade-clock-reload-check'
                    session.send(blade_clock)
                    assert session.expect(blade_clock+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    blade_body='blade-body-check' if boot==0 else 'blade-body-reload-check'
                    session.send(blade_body)
                    assert session.expect(blade_body+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    actor_path='actor-path-check' if boot==0 else 'actor-path-reload-check'
                    session.send(actor_path)
                    assert session.expect(actor_path+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    blade_ai='blade-ai-check' if boot==0 else 'blade-ai-reload-check'
                    session.send(blade_ai)
                    assert session.expect(blade_ai+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    toward_path='toward-path-check' if boot==0 else 'toward-path-reload-check'
                    session.send(toward_path)
                    assert session.expect(toward_path+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    toward_motion='toward-motion-check' if boot==0 else 'toward-motion-reload-check'
                    session.send(toward_motion)
                    assert session.expect(toward_motion+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    actor_motion='actor-motion-check' if boot==0 else 'actor-motion-reload-check'
                    session.send(actor_motion)
                    assert session.expect(actor_motion+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    movement='assassin-trap-movement-check' if boot==0 else 'assassin-trap-movement-reload-check'
                    session.send(movement)
                    assert session.expect(movement+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    trap='assassin-trap-creation-check' if boot==0 else 'assassin-trap-creation-reload-check'
                    session.send(trap)
                    assert session.expect(trap+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    valk='valkyrie-creation-check' if boot==0 else 'valkyrie-creation-reload-check'
                    session.send(valk)
                    assert session.expect(valk+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    affix='valkyrie-affix-check' if boot==0 else 'valkyrie-affix-reload-check'
                    session.send(affix)
                    assert session.expect(affix+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    properties='ordinary-properties-check' if boot==0 else 'ordinary-properties-reload-check'
                    session.send(properties)
                    assert session.expect(properties+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    claw='claw-mastery-check' if boot==0 else 'claw-mastery-reload-check'
                    session.send(claw)
                    assert session.expect(claw+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    burst='burst-speed-check' if boot==0 else 'burst-speed-reload-check'
                    session.send(burst)
                    assert session.expect(burst+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='burst-speed-result' if boot==0 else 'burst-speed-reload-result'
                    assert session.expect(marker+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('burst-speed-input-check')
                        assert session.expect(r'burst-speed-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'burst-speed-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'burst-speed-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    fade='fade-check' if boot==0 else 'fade-reload-check'
                    session.send(fade)
                    assert session.expect(fade+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='fade-result' if boot==0 else 'fade-reload-result'
                    assert session.expect(marker+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('fade-input-check')
                        assert session.expect(r'fade-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'fade-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'fade-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    psychic='psychic-hammer-check' if boot==0 else 'psychic-hammer-reload-check'
                    session.send(psychic)
                    assert session.expect(psychic+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='psychic-hammer-result' if boot==0 else 'psychic-hammer-reload-result'
                    assert session.expect(marker+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('psychic-hammer-input-check')
                        assert session.expect(r'psychic-hammer-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'psychic-hammer-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'psychic-hammer-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    cloak='cloak-check' if boot==0 else 'cloak-reload-check'
                    session.send(cloak)
                    assert session.expect(cloak+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='cloak-result' if boot==0 else 'cloak-reload-result'
                    assert session.expect(marker+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('cloak-input-check')
                        assert session.expect(r'cloak-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'cloak-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        ready=session.expect(r'cloak-input: reject-ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,2,ability,0,x,y,z))
                        ready=session.expect(r'cloak-input: unlocked-ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,3,ability,0,x,y,z))
                        assert session.expect(r'cloak-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    venom='venom-check' if boot==0 else 'venom-reload-check'
                    session.send(venom)
                    assert session.expect(venom+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='venom-result' if boot==0 else 'venom-reload-result'
                    assert session.expect(marker+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('venom-input-check')
                        assert session.expect(r'venom-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'venom-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'venom-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    mind_blast='mind-blast-check' if boot==0 else 'mind-blast-reload-check'
                    session.send(mind_blast)
                    assert session.expect(mind_blast+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='mind-blast-result' if boot==0 else 'mind-blast-reload-result'
                    assert session.expect(marker+r': (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    shock_web='shock-web-check' if boot==0 else 'shock-web-reload-check'
                    session.send(shock_web)
                    assert session.expect(shock_web+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='shock-web-result' if boot==0 else 'shock-web-reload-result'
                    assert session.expect(marker+r': (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('shock-web-input-check')
                        assert session.expect(r'shock-web-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'shock-web-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'shock-web-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    fire_blast='fire-blast-check' if boot==0 else 'fire-blast-reload-check'
                    session.send(fire_blast)
                    assert session.expect(fire_blast+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    marker='fire-blast-result' if boot==0 else 'fire-blast-reload-result'
                    assert session.expect(marker+r': (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('fire-blast-input-check')
                        assert session.expect(r'fire-blast-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'fire-blast-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'fire-blast-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('mind-blast-input-check')
                        assert session.expect(r'mind-blast-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'mind-blast-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'mind-blast-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    weapon_block='weapon-block-check' if boot==0 else 'weapon-block-reload-check'
                    session.send(weapon_block)
                    assert session.expect(weapon_block+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'weapon-block-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as equip_client:
                        threading.Thread(target=drain_fixture_client,args=(equip_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('weapon-block-input-check')
                        ready=session.expect(r'weapon-block-input: ready owner=(\d+) item=(\d+)')
                        assert session.expect(r'weapon-block-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        owner,item=map(int,ready.groups())
                        equip_client.sendall(struct.pack('>BIBI',0x13,item,1,owner))
                        assert session.expect(r'weapon-block-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    fury='lightning-fury-check' if boot==0 else 'lightning-fury-reload-check'
                    session.send(fury)
                    assert session.expect(fury+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('lightning-fury-input-check')
                        assert session.expect(r'lightning-fury-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'lightning-fury-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'lightning-fury-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    command = 'class-skills-check' if boot == 0 else 'class-skills-reload-check'
                    session.send(command)
                    assert session.expect(command+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                    if boot==0:
                        session.send('freeze-state-check')
                        assert session.expect(r'freeze-state-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    flight='weapon-flight-check' if boot==0 else 'weapon-flight-reload-check'
                    session.send(flight)
                    assert session.expect(flight+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    assert session.expect(r'weapon-flight-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-6000:]
                    bow_launch='bow-launch-check' if boot==0 else 'bow-launch-reload-check'
                    session.send(bow_launch)
                    assert session.expect(bow_launch+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    magic='magic-arrow-cast-check' if boot==0 else 'magic-arrow-cast-reload-check'
                    session.send(magic)
                    assert session.expect(magic+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as magic_client:
                        threading.Thread(target=drain_fixture_client,args=(magic_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('magic-arrow-input-check')
                        assert session.expect(r'magic-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'magic-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        magic_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'magic-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    multi='multiple-shot-check' if boot==0 else 'multiple-shot-reload-check'
                    session.send(multi)
                    assert session.expect(multi+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as multi_client:
                        threading.Thread(target=drain_fixture_client,args=(multi_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('multiple-shot-input-check')
                        assert session.expect(r'multiple-shot-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'multiple-shot-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        multi_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'multiple-shot-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    fire='fire-arrow-check' if boot==0 else 'fire-arrow-reload-check'
                    session.send(fire)
                    assert session.expect(fire+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as fire_client:
                        threading.Thread(target=drain_fixture_client,args=(fire_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('fire-arrow-input-check')
                        assert session.expect(r'fire-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'fire-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        fire_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'fire-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    cold='cold-arrow-check' if boot==0 else 'cold-arrow-reload-check'
                    session.send(cold)
                    assert session.expect(cold+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'cold-arrow-state-result: (passed|failed)',timeout=4).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('cold-arrow-input-check')
                        assert session.expect(r'cold-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'cold-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'cold-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    exploding='exploding-arrow-check' if boot==0 else 'exploding-arrow-reload-check'
                    session.send(exploding)
                    assert session.expect(exploding+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('exploding-arrow-input-check')
                        assert session.expect(r'exploding-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'exploding-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'exploding-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    ice='ice-arrow-check' if boot==0 else 'ice-arrow-reload-check'
                    session.send(ice)
                    assert session.expect(ice+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'ice-arrow-state-result: (passed|failed)',timeout=4).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('ice-arrow-input-check')
                        assert session.expect(r'ice-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'ice-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'ice-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    guided='guided-arrow-check' if boot==0 else 'guided-arrow-reload-check'
                    session.send(guided)
                    assert session.expect(guided+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('guided-arrow-input-check')
                        assert session.expect(r'guided-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'guided-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'guided-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    freezing='freezing-arrow-check' if boot==0 else 'freezing-arrow-reload-check'
                    session.send(freezing)
                    assert session.expect(freezing+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'freezing-arrow-state-result: (passed|failed)',timeout=5).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('freezing-arrow-input-check')
                        assert session.expect(r'freezing-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'freezing-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'freezing-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    immo='immolation-arrow-check' if boot==0 else 'immolation-arrow-reload-check'
                    session.send(immo)
                    assert session.expect(immo+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'immolation-arrow-state-result: (passed|failed)',timeout=7).group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('immolation-arrow-input-check')
                        assert session.expect(r'immolation-arrow-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'immolation-arrow-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'immolation-arrow-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    strafe='strafe-check' if boot==0 else 'strafe-reload-check'
                    session.send(strafe)
                    assert session.expect(strafe+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as cold_client:
                        threading.Thread(target=drain_fixture_client,args=(cold_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send('strafe-input-check')
                        assert session.expect(r'strafe-input-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'strafe-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        cold_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'strafe-input-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    time.sleep(.15)
                    leech='weapon-leech-check' if boot==0 else 'weapon-leech-reload-check'
                    session.send(leech)
                    assert session.expect(leech+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    crushing='weapon-crushing-check' if boot==0 else 'weapon-crushing-reload-check'
                    session.send(crushing)
                    assert session.expect(crushing+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    life_tap='life-tap-check' if boot==0 else 'life-tap-reload-check'
                    session.send(life_tap)
                    assert session.expect(life_tap+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'life-tap-result: (passed|failed)',timeout=20).group(1)=='passed',logpath.read_text()[-6000:]
                    inner_sight='inner-sight-check' if boot==0 else 'inner-sight-reload-check'
                    session.send(inner_sight)
                    assert session.expect(inner_sight+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'inner-sight-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                    session.send('weapon-sequence-rate-check')
                    assert session.expect(r'weapon-sequence-rate-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    fend='fend-check' if boot==0 else 'fend-reload-check'
                    session.send(fend)
                    assert session.expect(fend+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        with socket.create_connection(('127.0.0.1',port),timeout=5) as fend_client:
                            threading.Thread(target=drain_fixture_client,args=(fend_client,),daemon=True).start()
                            time.sleep(.15)
                            session.send('fend-loop-check')
                            assert session.expect(r'fend-loop-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                            assert session.expect(r'fend-loop-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                            fend_client.shutdown(socket.SHUT_RDWR)
                        time.sleep(.15)
                    impale='impale-check' if boot==0 else 'impale-reload-check'
                    session.send(impale)
                    assert session.expect(impale+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'impale-slow-expiry: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    jab='jab-check' if boot==0 else 'jab-reload-check'
                    session.send(jab)
                    assert session.expect(jab+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    power_strike='power-strike-check' if boot==0 else 'power-strike-reload-check'
                    session.send(power_strike)
                    assert session.expect(power_strike+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    charged_strike='charged-strike-check' if boot==0 else 'charged-strike-reload-check'
                    session.send(charged_strike)
                    assert session.expect(charged_strike+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        for result in ('charged-strike-native-bolts','charged-strike-expiry-start','charged-strike-expiry','charged-strike-result'):
                            assert session.expect(result+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    else:
                        assert session.expect('charged-strike-reload-result'+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    pierce='amazon-pierce-check' if boot==0 else 'amazon-pierce-reload-check'
                    session.send(pierce)
                    assert session.expect(pierce+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    dodge='amazon-dodge-check' if boot==0 else 'amazon-dodge-reload-check'
                    session.send(dodge)
                    assert session.expect(dodge+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    avoid='amazon-avoid-check' if boot==0 else 'amazon-avoid-reload-check'
                    session.send(avoid)
                    assert session.expect(avoid+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'amazon-avoid-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    evade='amazon-evade-check' if boot==0 else 'amazon-evade-reload-check'
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as evade_client:
                        threading.Thread(target=drain_fixture_client,args=(evade_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send(evade)
                        assert session.expect(evade+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        # The attached fixture uses the normal logged-in parser.
                        # Send a real ping so this is not a silent unauthenticated socket.
                        evade_client.sendall(b'\x73\x00')
                        assert session.expect(r'amazon-evade-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        evade_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.15)
                    slow_component='slow-missiles-component-check' if boot==0 else 'slow-missiles-component-reload-check'
                    session.send(slow_component)
                    assert session.expect(slow_component+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'slow-missiles-component-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    slow_bolts='slow-missiles-bolts-check' if boot==0 else 'slow-missiles-bolts-reload-check'
                    session.send(slow_bolts)
                    assert session.expect(slow_bolts+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'slow-missiles-bolts-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    hostile_firebolt='hostile-firebolt-check' if boot==0 else 'hostile-firebolt-reload-check'
                    session.send(hostile_firebolt)
                    assert session.expect(hostile_firebolt+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'hostile-firebolt-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    decoy='decoy-component-check' if boot==0 else 'decoy-component-reload-check'
                    session.send(decoy)
                    assert session.expect(decoy+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'decoy-component-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    decoy_cast='decoy-check' if boot==0 else 'decoy-reload-check'
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as decoy_client:
                        threading.Thread(target=drain_fixture_client,args=(decoy_client,),daemon=True).start()
                        time.sleep(.15)
                        session.send(decoy_cast)
                        assert session.expect(decoy_cast+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        ready=session.expect(r'decoy-input: ready ability=(\d+) x=(\d+) y=(\d+) z=(-?\d+)')
                        ability,x,y,z=map(int,ready.groups())
                        decoy_client.sendall(struct.pack('>BHHBBIBIHHb',0xBF,21,0xF2,7,3,1,ability,0,x,y,z))
                        assert session.expect(r'decoy-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        decoy_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.2)
                    session.send('decoy-disconnect-check')
                    assert session.expect(r'decoy-disconnect-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]

                    penetrate='amazon-penetrate-check' if boot==0 else 'amazon-penetrate-reload-check'
                    session.send(penetrate)
                    assert session.expect(penetrate+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    amazon='amazon-critical-check' if boot==0 else 'amazon-critical-reload-check'
                    session.send(amazon)
                    assert session.expect(amazon+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    bow='bow-projectile-check' if boot==0 else 'bow-projectile-reload-check'
                    session.send(bow)
                    assert session.expect(bow+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    session.send('fan-check')
                    assert session.expect(r'fan-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-6000:]
                    assert session.expect(r'fan-result: (passed|failed)',timeout=12).group(1) == 'passed', logpath.read_text()[-6000:]
                    if boot == 0:
                        session.send('class-skills-ai-check')
                        assert session.expect(r'class-skills-ai-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('sorceress-skills-check')
                        start = session.expect(r'sorceress-skills-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'sorceress-skills-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('enchant-check')
                        assert session.expect(r'enchant-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('fire-ground-check')
                        start = session.expect(r'fire-ground-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'fire-ground-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('meteor-check')
                        start = session.expect(r'meteor-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'meteor-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('blizzard-check')
                        start = session.expect(r'blizzard-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'blizzard-result: (passed|failed)',timeout=10).group(1) == 'passed', logpath.read_text()[-5000:]
                        with fixture_connection(session,port):
                            session.send('frozen-orb-check')
                            start = session.expect(r'frozen-orb-(check|result): (passed|failed)')
                            assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                            if start.group(1) == 'check':
                                assert session.expect(r'frozen-orb-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('hydra-check')
                        start = session.expect(r'hydra-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'hydra-result: (passed|failed)',timeout=15).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('inferno-primitives-check')
                        start = session.expect(r'inferno-primitives-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'inferno-primitives-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('chain-lightning-check')
                        start = session.expect(r'chain-lightning-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'chain-lightning-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-aura-check')
                        start = session.expect(r'paladin-aura-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-aura-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-resistance-check')
                        start = session.expect(r'paladin-resistance-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-resistance-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-travel-check')
                        start = session.expect(r'paladin-travel-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-travel-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-offense-check')
                        start = session.expect(r'paladin-offense-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-offense-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-element-check')
                        start = session.expect(r'paladin-element-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-element-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('holy-bolt-check')
                        start = session.expect(r'holy-bolt-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'holy-bolt-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('heaven-fist-check')
                        start = session.expect(r'heaven-fist-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'heaven-fist-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('blessed-hammer-check')
                        start = session.expect(r'blessed-hammer-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'blessed-hammer-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-thorns-check')
                        start = session.expect(r'paladin-thorns-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-thorns-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-conviction-check')
                        start = session.expect(r'paladin-conviction-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-conviction-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('holy-shield-check')
                        start = session.expect(r'holy-shield-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'holy-shield-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('vengeance-check')
                        assert session.expect(r'vengeance-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('sacrifice-check')
                        assert session.expect(r'sacrifice-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('smite-check')
                        assert session.expect(r'smite-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        assert session.expect(r'smite-result: (passed|failed)',timeout=12).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('zeal-check')
                        assert session.expect(r'zeal-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('charge-check')
                        assert session.expect(r'charge-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('charge-motion-check')
                        assert session.expect(r'charge-motion-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('damage-rounding-check')
                        assert session.expect(r'damage-rounding-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('resource-load-check')
                        assert session.expect(r'resource-load-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-resource-check')
                        start = session.expect(r'paladin-resource-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-resource-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('charged-bolt-check')
                        start = session.expect(r'charged-bolt-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'charged-bolt-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('sorceress-lightning-check')
                        start = session.expect(r'sorceress-lightning-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'sorceress-lightning-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        with fixture_connection(session,port):
                            session.send('thunderstorm-check')
                            start = session.expect(r'thunderstorm-(check|result): (passed|failed)')
                            assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                            if start.group(1) == 'check':
                                assert session.expect(r'thunderstorm-result: (passed|failed)',timeout=20).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('bone-barriers-check')
                        start = session.expect(r'bone-barriers-(check|result): (passed|failed)',timeout=45)
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        assert session.expect(r'bone-barriers-result: (passed|failed)',timeout=45).group(1) == 'passed', logpath.read_text()[-5000:]
                    else:
                        session.send('sorceress-skills-reload-check')
                        assert session.expect(r'sorceress-skills-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('enchant-reload-check')
                        assert session.expect(r'enchant-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('fire-ground-reload-check')
                        start = session.expect(r'fire-ground-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'fire-ground-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('meteor-reload-check')
                        start = session.expect(r'meteor-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'meteor-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('blizzard-reload-check')
                        start = session.expect(r'blizzard-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'blizzard-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('frozen-orb-reload-check')
                        start = session.expect(r'frozen-orb-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'frozen-orb-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('hydra-reload-check')
                        start = session.expect(r'hydra-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'hydra-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('inferno-primitives-reload-check')
                        start = session.expect(r'inferno-primitives-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'inferno-primitives-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('chain-lightning-reload-check')
                        start = session.expect(r'chain-lightning-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'chain-lightning-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-aura-reload-check')
                        start = session.expect(r'paladin-aura-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-aura-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-resistance-reload-check')
                        start = session.expect(r'paladin-resistance-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-resistance-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-travel-reload-check')
                        start = session.expect(r'paladin-travel-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-travel-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-offense-reload-check')
                        start = session.expect(r'paladin-offense-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-offense-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-element-reload-check')
                        start = session.expect(r'paladin-element-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-element-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('holy-bolt-reload-check')
                        start = session.expect(r'holy-bolt-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'holy-bolt-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('heaven-fist-reload-check')
                        start = session.expect(r'heaven-fist-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'heaven-fist-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('blessed-hammer-reload-check')
                        start = session.expect(r'blessed-hammer-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'blessed-hammer-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-thorns-reload-check')
                        start = session.expect(r'paladin-thorns-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-thorns-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-conviction-reload-check')
                        start = session.expect(r'paladin-conviction-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-conviction-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('holy-shield-reload-check')
                        start = session.expect(r'holy-shield-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'holy-shield-reload-result: (passed|failed)',timeout=14).group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('vengeance-reload-check')
                        assert session.expect(r'vengeance-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('sacrifice-reload-check')
                        assert session.expect(r'sacrifice-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('smite-reload-check')
                        assert session.expect(r'smite-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('zeal-reload-check')
                        assert session.expect(r'zeal-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('charge-reload-check')
                        assert session.expect(r'charge-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('charge-motion-check')
                        assert session.expect(r'charge-motion-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('damage-rounding-reload-check')
                        assert session.expect(r'damage-rounding-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('resource-load-reload-check')
                        assert session.expect(r'resource-load-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('paladin-resource-reload-check')
                        start = session.expect(r'paladin-resource-reload-(check|result): (passed|failed)')
                        assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                        if start.group(1) == 'check':
                            assert session.expect(r'paladin-resource-reload-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        session.send('bone-barriers-reload-check')
                        assert session.expect(r'bone-barriers-reload-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                        with fixture_connection(session,port):
                            session.send('thunderstorm-reload-check')
                            start = session.expect(r'thunderstorm-reload-(check|result): (passed|failed)')
                            assert start.group(2) == 'passed', logpath.read_text()[-5000:]
                            if start.group(1) == 'check':
                                assert session.expect(r'thunderstorm-reload-result: (passed|failed)',timeout=8).group(1) == 'passed', logpath.read_text()[-5000:]
                    if boot == 0 and os.environ.get('SANCTUARY_FIRST_LOOP_AUDIT'):
                        session.send('first-loop-catalogue-check')
                        assert session.expect(r'first-loop-catalogue-check: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                    if os.environ.get('SANCTUARY_TEST_NAMED_GEAR') == '1':
                        named = 'named-gear-check' if boot == 0 else 'named-gear-reload-check'
                        session.send(named)
                        assert session.expect(named+r': (passed|failed)', timeout=120).group(1) == 'passed', logpath.read_text()[-6000:]
                    names = 'class-names-check' if boot == 0 else 'class-names-reload-check'
                    session.send(names)
                    assert session.expect(names+r': (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                    if boot == 0:
                        session.send('class-skills-projectiles-check')
                        assert session.expect(r'class-skills-projectiles-result: (passed|failed)').group(1) == 'passed', logpath.read_text()[-5000:]
                    if boot==0:
                        session.send('sanctuary-aura-check')
                        assert session.expect(r'sanctuary-aura-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'sanctuary-aura-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        session.send('holy-freeze-check')
                        assert session.expect(r'holy-freeze-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'holy-freeze-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        session.send('conversion-check')
                        assert session.expect(r'conversion-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'conversion-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    else:
                        session.send('sanctuary-aura-reload-check')
                        assert session.expect(r'sanctuary-aura-reload-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'sanctuary-aura-reload-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        session.send('holy-freeze-reload-check')
                        assert session.expect(r'holy-freeze-reload-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'holy-freeze-reload-result: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        session.send('conversion-reload-check')
                        assert session.expect(r'conversion-reload-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    passive_command='barbarian-passives-check' if boot==0 else 'barbarian-passives-reload-check'
                    session.send(passive_command)
                    assert session.expect(passive_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'barbarian-passives-result: (passed|failed)',timeout=9).group(1)=='passed',logpath.read_text()[-6000:]
                    mastery_command='barbarian-masteries-check' if boot==0 else 'barbarian-masteries-reload-check'
                    session.send(mastery_command)
                    assert session.expect(mastery_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    throwing_command='throwing-mastery-check' if boot==0 else 'throwing-mastery-reload-check'
                    session.send(throwing_command)
                    assert session.expect(throwing_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    hands_command='weapon-hands-check' if boot==0 else 'weapon-hands-reload-check'
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as whirlwind_client:
                        threading.Thread(target=drain_fixture_client,args=(whirlwind_client,),daemon=True).start()
                        time.sleep(.15)
                        whirlwind_command='whirlwind-check' if boot==0 else 'whirlwind-reload-check'
                        session.send(whirlwind_command)
                        assert session.expect(whirlwind_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'whirlwind-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                        whirlwind_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.15)
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as double_throw_client:
                        threading.Thread(target=drain_fixture_client,args=(double_throw_client,),daemon=True).start()
                        time.sleep(.15)
                        double_throw_command='double-throw-check' if boot==0 else 'double-throw-reload-check'
                        session.send(double_throw_command)
                        assert session.expect(double_throw_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'double-throw-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                        double_throw_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.15)
                    session.send('leap-geometry-check')
                    assert session.expect(r'leap-geometry-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    leap_command='leap-check' if boot==0 else 'leap-reload-check'
                    session.send(leap_command)
                    assert session.expect(leap_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'leap-result: (passed|failed)',timeout=10).group(1)=='passed',logpath.read_text()[-6000:]
                    session.send(hands_command)
                    assert session.expect(hands_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as equip_client:
                        threading.Thread(target=drain_fixture_client,args=(equip_client,),daemon=True).start()
                        time.sleep(.15)
                        equip_command='dual-equip-check' if boot==0 else 'dual-equip-reload-check'
                        session.send(equip_command)
                        ready=session.expect(r'dual-equip-network-ready: (\d+) (\d+)')
                        assert session.expect(equip_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        owner,item=map(int,ready.groups())
                        equip_client.sendall(struct.pack('>BIBI',0x13,item,1,owner))
                        assert session.expect(r'dual-equip-network-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                        save_snapshot(session)
                        equip_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.15)
                    attack_command='barbarian-attacks-check' if boot==0 else 'barbarian-attacks-reload-check'
                    session.send(attack_command)
                    assert session.expect(attack_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    if boot==0:
                        assert session.expect(r'barbarian-attacks-result: (passed|failed)',timeout=15).group(1)=='passed',logpath.read_text()[-6000:]
                    # An actual disposable connection keeps the normal class combat loop active.
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as concentrate_client:
                        threading.Thread(target=drain_fixture_client,args=(concentrate_client,),daemon=True).start()
                        time.sleep(.15)
                        concentrate_command='concentrate-check' if boot==0 else 'concentrate-reload-check'
                        session.send(concentrate_command)
                        assert session.expect(concentrate_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'concentrate-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                        save_snapshot(session)
                        concentrate_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.15)
                    session.send('concentrate-disconnect-check')
                    assert session.expect(r'concentrate-disconnect-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as berserk_client:
                        threading.Thread(target=drain_fixture_client,args=(berserk_client,),daemon=True).start()
                        time.sleep(.15)
                        berserk_command='berserk-check' if boot==0 else 'berserk-reload-check'
                        session.send(berserk_command)
                        assert session.expect(berserk_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'berserk-result: (passed|failed)',timeout=10).group(1)=='passed',logpath.read_text()[-6000:]
                        session.send('berserk-snapshot-check')
                        assert session.expect(r'berserk-snapshot-result: (passed|failed)',timeout=5).group(1)=='passed',logpath.read_text()[-6000:]
                        save_snapshot(session)
                        berserk_client.shutdown(socket.SHUT_RDWR)
                    time.sleep(.15)
                    session.send('berserk-disconnect-check')
                    assert session.expect(r'berserk-disconnect-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    basis_command='resource-basis-check' if boot==0 else 'resource-basis-reload-check'
                    session.send(basis_command)
                    assert session.expect(basis_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    shout_command='shout-check' if boot==0 else 'shout-reload-check'
                    session.send(shout_command)
                    assert session.expect(shout_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'shout-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    orders_command='battle-orders-check' if boot==0 else 'battle-orders-reload-check'
                    session.send(orders_command)
                    assert session.expect(orders_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'battle-orders-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    command_command='battle-command-check' if boot==0 else 'battle-command-reload-check'
                    session.send(command_command)
                    assert session.expect(command_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'battle-command-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    howl_command='howl-check' if boot==0 else 'howl-reload-check'
                    session.send(howl_command)
                    assert session.expect(howl_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'howl-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    cry_command='battlecry-check' if boot==0 else 'battlecry-reload-check'
                    session.send(cry_command)
                    assert session.expect(cry_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'battlecry-result: (passed|failed)',timeout=20).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    taunt_command='taunt-check' if boot==0 else 'taunt-reload-check'
                    session.send(taunt_command)
                    assert session.expect(taunt_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'taunt-result: (passed|failed)',timeout=8).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    session.send('find-item-primitives-check')
                    assert session.expect(r'find-item-primitives-check: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    warcry_command='warcry-check' if boot==0 else 'warcry-reload-check'
                    session.send(warcry_command)
                    assert session.expect(warcry_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                    assert session.expect(r'warcry-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                    save_snapshot(session)
                    with socket.create_connection(('127.0.0.1',port),timeout=5) as find_item_client:
                        threading.Thread(target=drain_fixture_client,args=(find_item_client,),daemon=True).start()
                        time.sleep(.15)
                        find_item_command='find-item-check' if boot==0 else 'find-item-reload-check'
                        session.send(find_item_command)
                        assert session.expect(find_item_command+r': (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        assert session.expect(r'find-item-result: (passed|failed)',timeout=12).group(1)=='passed',logpath.read_text()[-6000:]
                        session.send('find-item-decay-check')
                        assert session.expect(r'find-item-decay-check: (passed|failed)').group(1)=='passed'
                        assert session.expect(r'find-item-decay-result: (passed|failed)',timeout=3).group(1)=='passed',logpath.read_text()[-6000:]
                        save_snapshot(session)
                    if boot<2:
                        session.send('blade-offline-stage')
                        assert session.expect(r'blade-offline-stage: (passed|failed)').group(1)=='passed',logpath.read_text()[-6000:]
                        save_snapshot(session)
                    session.send('shutdown'); session.process.wait(timeout=20)
                finally:
                    session.close()
    print('Legacy connected fixture smoke passed, including two save/reload cycles.' if connections_only else 'Native class skills and projectile checks passed, including two save/reload cycles.')


if __name__ == '__main__':
    import argparse
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--connections-only',action='store_true')
    check(connections_only=parser.parse_args().connections_only)
