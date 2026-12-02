"""Writes the three-copy spectator battery: one scenario per copy for each case, and the card manifest.

Every case starts the same way: Gog hosts, Steam and Lia join, the three walk into the Massive Moss Charger's
wait and the fight starts. Each case then adds what happens during the fight, and ends by checking that every
copy is back in play: those who died at their bench, the others free where they stand, with the screen visible.

Usage: py -3 generate.py
"""
import json
import os

BOSS = 'Mega Moss Charger'
FSM = 'Mossy Control'
FIGHT = 'massive-moss-charger'
ARENA = 'Fungus1_29'
COPIES = ('gog', 'steam', 'third')
NAMES = {'gog': 'Gog', 'steam': 'Steam', 'third': 'Lia'}
WORLD = {'falseFields': 'megaMossChargerDefeated,megaMossChargerEncountered',
         'intFields': 'nailDamage=21,health=9,maxHealth=9,maxHealthBase=9'}


def step(action, timeout=30, phase=None, **args):
    entry = {'action': action, 'args': {k: str(v).lower() if isinstance(v, bool) else str(v) for k, v in args.items()},
             'timeoutSeconds': timeout}
    if phase:
        entry['phase'] = phase
    return entry


class Case:
    """The fight-time steps of each copy. Signals are prefixed with the case id, so cases never read each other's."""

    def __init__(self, id, killer='gog', died=(), arrive=None):
        self.id = id
        self.killer = killer
        self.died = set(died)
        self.arrive = arrive or {}
        self.body = {copy: [] for copy in COPIES}

    def signal(self, name):
        return step('signal', name=f'{self.id}-{name}')

    def wait_for(self, name, timeout=240):
        return step('waitForSignal', timeout, name=f'{self.id}-{name}')

    def add(self, copy, *steps):
        self.body[copy].extend(steps)
        return self

    def die(self, copy, expect='watching', watch=None):
        """A death through the native damage path, then where the dead player must end up."""
        steps = [step('keepInvincible', 10, value=False), step('fatalHit', 60), self.signal(f'{copy}-dying'),
                 step('assertSpectator', 120, expected=expect)]
        if watch:
            steps.append(step('watchedPlayer', 60, username=watch))
        steps.append(self.signal(f'{copy}-{expect}'))
        return steps


def opening(case, copy):
    if copy == 'gog':
        steps = [step('resetSession', 90, host=True), step('waitForMenu', 90), step('wait', seconds=3),
                 step('armNextLoad', 30, 'arrange', slot=4, scene='Town', gate='bot1', forget=f'{ARENA}/*', **WORLD),
                 step('hostServer', 90, 'arrange', slot=4, username='Gog')]
    else:
        # Lia joins only after Steam is in: a player whose login is still under way when another one connects is
        # missing from that one's player list, which keeps the round from ever seeing all three.
        steps = [step('resetSession', 90), step('waitForMenu', 90), case.wait_for('hosted')]
        if copy == 'third':
            steps += [case.wait_for('steam-in')]
        steps += [step('armNextLoad', 30, 'arrange', slot=4, scene='Town', gate='bot1'),
                  step('joinServer', 120, address='127.0.0.1', username=NAMES[copy])]
        if copy == 'steam':
            steps += [case.signal('steam-in')]
    steps += [step('recordRound', 10, copy=copy, boss=BOSS, fsm=FSM)]
    if copy == 'gog':
        steps += [step('getUp', 30, 'arrange'), step('wait', seconds=1), case.signal('hosted'),
                  case.wait_for('steam-joined'), case.wait_for('third-joined'), step('expectConnected', 60, others=2),
                  step('prepareBossWorld', 60, 'arrange', scenes=ARENA, server=True, **WORLD),
                  step('expectFightActive', fight=FIGHT, active=False), case.signal('clean'),
                  step('goToScene', 90, 'arrange', scene=ARENA, gate='right1'), step('expectSceneHost', 90, value=True),
                  step('keepInvincible', 10, 'arrange'), step('walk', direction='left', seconds=20),
                  step('expectFightWait', 90, kind='gated', fight=FIGHT, boss=BOSS, fsm=FSM), case.signal('held')]
    else:
        steps += [step('wait', seconds=1), step('expectConnected', 240, others=2), case.signal(f'{copy}-joined'),
                  case.wait_for('clean'), case.wait_for('held')]
        if copy == 'third':
            # The approach checks the distance to the first other knight in the room; entering beside Steam would
            # make that Steam instead of the waiting host.
            steps += [step('wait', seconds=4)]
        steps += [step('goToScene', 90, 'arrange', scene=ARENA, gate='right1'), step('keepInvincible', 10, 'arrange')]
        steps += case.arrive.get(copy, [step('approachPlayer', 120, boss=BOSS)])
    if copy not in case.arrive:
        steps += [step('expectFightActive', 90, fight=FIGHT, active=True)]
    steps += [case.signal(f'{copy}-fighting')]
    return steps


def closing(case, copy):
    steps = []
    if copy == case.killer:
        steps += [step('nailFight', 600, boss=BOSS)]
    if copy == case.killer or (case.killer is None and copy == 'gog'):
        steps += [step('expectFightActive', 120, fight=FIGHT, active=False), case.signal('over')]
    else:
        steps += [case.wait_for('over', 700)]
    steps += [step('assertSpectator', 120, expected='bench' if copy in case.died else 'free'),
              case.signal(f'{copy}-done')]
    if copy == 'gog':
        steps += [case.wait_for('steam-done', 240), case.wait_for('third-done', 240), step('wait', seconds=3)]
    else:
        steps += [step('wait', seconds=3)]
    return steps + [step('handOver', 90)]


def everyone_fighting(case, copy):
    return [case.wait_for(f'{other}-fighting', 240) for other in COPIES if other != copy]


def cases():
    out = []

    # 1 and 11: one player dies, the others win, the spectator returns to the bench.
    c = Case('one-death', died=['steam'])
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'))
    c.add('gog', c.wait_for('steam-watching'))
    out.append(c)

    # 2: two deaths in sequence; the second watches the last living player.
    c = Case('sequential', died=['steam', 'third'])
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'))
    c.add('third', *everyone_fighting(c, 'third'), c.wait_for('steam-watching'), *c.die('third', watch='Gog'))
    c.add('steam', step('watchedPlayer', 60, username='Gog'))
    c.add('gog', c.wait_for('third-watching'))
    out.append(c)

    # 3: two deaths in the same frame, released by one signal.
    c = Case('simultaneous', died=['steam', 'third'])
    for copy in ('steam', 'third'):
        c.add(copy, *everyone_fighting(c, copy), c.signal(f'{copy}-ready'), c.wait_for('go'), *c.die(copy, watch='Gog'))
    c.add('gog', c.wait_for('steam-ready'), c.wait_for('third-ready'), c.signal('go'),
          c.wait_for('steam-watching'), c.wait_for('third-watching'))
    out.append(c)

    # 4: the scene host dies; the fight moves to a new host and Steam finishes it.
    c = Case('host-dies', killer='steam', died=['gog'])
    c.add('gog', *everyone_fighting(c, 'gog'), *c.die('gog'))
    c.add('steam', c.wait_for('gog-watching'), step('wait', seconds=3))
    out.append(c)

    # 5: a death during the countdown, before the fight is active: a native death and bench, the others fight on.
    c = Case('countdown-death', died=['steam'], arrive={'steam': [
        # approachPlayer returns only once the fight has started, so the walk here stops as soon as the wait holds.
        step('walk', 60, direction='player', seconds=40), step('expectCountdown', 60, number=2),
        step('keepInvincible', 10, value=False), step('fatalHit', 60)]})
    c.add('steam', step('assertSpectator', 120, expected='bench'), c.signal('steam-bench'))
    c.add('gog', c.wait_for('steam-bench', 240))
    out.append(c)

    # 6: a death while another player's death animation still plays.
    c = Case('death-during-death', died=['steam', 'third'])
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'))
    c.add('third', *everyone_fighting(c, 'third'), c.wait_for('steam-dying'), step('wait', seconds=1),
          *c.die('third', watch='Gog'))
    c.add('gog', c.wait_for('steam-watching'), c.wait_for('third-watching'))
    out.append(c)

    # 7: the watched player dies; the spectator moves on by itself.
    c = Case('watched-dies', died=['steam', 'third'])
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'),
          step('watchedPlayer', 30, username='Lia', switch='seek'), c.signal('steam-on-lia'),
          c.wait_for('third-watching'), step('watchedPlayer', 60, username='Gog'), c.signal('steam-retargeted'))
    c.add('third', *everyone_fighting(c, 'third'), c.wait_for('steam-on-lia'), *c.die('third', watch='Gog'))
    c.add('gog', c.wait_for('steam-retargeted'))
    out.append(c)

    # 9: the spectator switches back and forth as fast as the buttons allow.
    c = Case('rapid-switch', died=['steam'])
    rapid = []
    for i in range(8):
        rapid += [step('watchedPlayer', 30, username='Lia' if i % 2 == 0 else 'Gog', switch='seek'), step('wait', seconds=0.2)]
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'), *rapid,
          step('assertSpectator', 60, expected='watching'), c.signal('steam-switched'))
    c.add('gog', c.wait_for('steam-switched'))
    out.append(c)

    # 10: the scene host changes in bursts while a spectator watches.
    c = Case('handover-watching', died=['steam'])
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'), c.wait_for('handovers-done', 120),
          step('assertSpectator', 60, expected='watching'), c.signal('steam-still-watching'))
    c.add('gog', c.wait_for('steam-watching'),
          step('forceHandover', 10, seed=7, min=0.2, max=0.5, burst=5, pause=2, count=15), step('wait', 40, seconds=15),
          c.signal('handovers-done'), c.wait_for('steam-still-watching'))
    out.append(c)

    # 12: all three die at once; nobody is left to watch.
    c = Case('all-at-once', killer=None, died=COPIES)
    for copy in COPIES:
        c.add(copy, *everyone_fighting(c, copy), c.signal(f'{copy}-ready'),
              *[c.wait_for(f'{other}-ready') for other in COPIES if other != copy], step('wait', seconds=1),
              step('keepInvincible', 10, value=False), step('fatalHit', 60), step('assertSpectator', 120, expected='bench'))
    out.append(c)

    # 13: two die and watch; then the last living player dies with the boss alive.
    c = Case('last-dies', killer=None, died=COPIES)
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'))
    c.add('third', *everyone_fighting(c, 'third'), c.wait_for('steam-watching'), *c.die('third', watch='Gog'))
    c.add('gog', c.wait_for('third-watching'), step('wait', seconds=2), step('keepInvincible', 10, value=False),
          step('fatalHit', 60), step('assertSpectator', 120, expected='bench'))
    out.append(c)

    # 15: a player dies in the same frame the boss dies.
    c = Case('death-at-win', killer=None, died=['steam'])
    c.add('steam', *everyone_fighting(c, 'steam'), c.signal('steam-ready'), c.wait_for('go'),
          step('keepInvincible', 10, value=False), step('fatalHit', 60))
    c.add('gog', c.wait_for('steam-ready'), c.signal('go'), step('defeatBoss', 60, boss=BOSS),
          step('expectFightActive', 120, fight=FIGHT, active=False), c.signal('over'))
    c.add('third', c.wait_for('over', 240))
    out.append(c)

    # 16, 18 and 19: the watched player walks out of the arena; the spectator moves on. That player then walks
    # back in during the fight and joins as a spectator without dying.
    c = Case('leave-and-return', died=['steam'])
    c.add('steam', *everyone_fighting(c, 'steam'), *c.die('steam'),
          step('watchedPlayer', 30, username='Lia', switch='seek'), c.signal('steam-on-lia'),
          c.wait_for('third-left'), step('watchedPlayer', 60, username='Gog'), c.signal('steam-retargeted'))
    c.add('third', *everyone_fighting(c, 'third'), c.wait_for('steam-on-lia'), step('leaveRoom', 60, direction='right', seconds=40),
          c.signal('third-left'), c.wait_for('steam-retargeted'), step('wait', seconds=2),
          step('goToScene', 90, scene=ARENA, gate='right1'), step('assertSpectator', 120, expected='watching'),
          c.signal('third-watching'))
    c.add('gog', c.wait_for('third-watching', 300))
    out.append(c)

    # 20: a player is entering the arena when the boss dies.
    c = Case('enter-at-win', killer=None)
    c.add('third', *everyone_fighting(c, 'third'), step('leaveRoom', 60, direction='right', seconds=40),
          step('wait', seconds=2), c.signal('entering'), step('goToScene', 90, scene=ARENA, gate='right1'))
    c.add('gog', c.wait_for('entering'), step('defeatBoss', 60, boss=BOSS),
          step('expectFightActive', 120, fight=FIGHT, active=False), c.signal('over'))
    c.add('steam', c.wait_for('over', 240))
    out.append(c)

    # 21: a player is entering the arena when another one dies.
    c = Case('enter-at-death', died=['steam'])
    c.add('third', *everyone_fighting(c, 'third'), step('leaveRoom', 60, direction='right', seconds=40),
          step('wait', seconds=2), c.signal('entering'), step('goToScene', 90, scene=ARENA, gate='right1'),
          step('assertSpectator', 120, expected='watching'), c.signal('third-watching'))
    c.add('steam', *everyone_fighting(c, 'steam'), c.wait_for('entering'), *c.die('steam'))
    c.add('gog', c.wait_for('steam-watching'), c.wait_for('third-watching'))
    out.append(c)
    return out


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    manifest = []
    for case in cases():
        for copy in COPIES:
            scenario = {'name': f'{case.id}-{copy}', 'allowInvincible': True,
                        'steps': opening(case, copy) + case.body[copy] + closing(case, copy)}
            with open(os.path.join(here, f'{case.id}-{copy}.json'), 'w', encoding='utf-8') as f:
                json.dump(scenario, f, indent=1)
        manifest.append({'id': case.id, **{copy: f'{case.id}-{copy}.json' for copy in COPIES}})
    with open(os.path.join(here, 'card.json'), 'w', encoding='utf-8') as f:
        json.dump({'card': 'death-and-spectator-spectator', 'cases': manifest}, f)


if __name__ == '__main__':
    main()
