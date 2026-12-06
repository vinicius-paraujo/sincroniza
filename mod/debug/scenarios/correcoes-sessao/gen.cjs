// Generates the scenario for the fixes from a real session: an item taken while the knight walks to it, a vine
// cut while another copy cuts it too, and a Squit that must wake for a player other than the scene host.
const fs = require('fs');
const address = process.env.ADDR || '127.0.0.1';
const s = (action, args = {}, timeoutSeconds) => (timeoutSeconds ? { action, args, timeoutSeconds } : { action, args });
const sig = name => s('signal', { name: 'cs-' + name });
const wait = name => s('waitForSignal', { name: 'cs-' + name }, 300);
const traced = 'Shiny Item,Inspect Region,Mosquito (2),Vine Platform (2),Vine Platform (6)';
const common = [s('getUp', {}, 60), s('traceModLog'), s('traceScenes'), s('traceFsmStates', { objects: traced }), s('keepInvincible')];
const chase = 'Startle,Chase Start,Chase - In Sight,Chase - Out of Sight,Attack Antic,Attack Aim,Check Dir,Lunge L,Lunge R,Lunging,Pull Out,Recover,Stop';

const gog = [
  s('resetSession', { host: 'true' }), s('waitForMenu'),
  s('hostServer', { slot: '4', username: 'Gog' }, 240), sig('hosted'), wait('steam-joined'),
  s('expectConnected', { others: '1' }), ...common,
  // The item: another player's pickup reaches this copy while the knight is walked to the item.
  s('goToScene', { scene: 'Crossroads_01', gate: 'left1' }, 90),
  s('expectFsmState', { object: 'Shiny Item', fsm: 'Shiny Control', states: 'Idle' }, 30),
  s('placeKnight', { x: '40.6', y: '31.6' }), s('wait', { seconds: '1' }),
  s('expectFsmState', { object: 'Inspect Region', fsm: 'inspect', states: 'In Range' }, 15),
  s('fightFsm', { object: 'Inspect Region', fsm: 'inspect', event: 'UP PRESSED' }),
  s('driveFsm', { object: 'Shiny Item', fsm: 'Shiny Control', state: 'Destroy' }),
  s('expectModLog', { text: 'Crossroads_01/Shiny Item: inspection ended' }, 15),
  s('expectHeroControl', {}, 30),
  sig('item-done-gog'),
  // Greenpath: this copy hosts the room and stays at its left end, far from the Squit.
  s('resetSceneState', { scene: 'Fungus1_06', ids: 'Vine Platform (2),Vine Platform (6)' }), s('goToScene', { scene: 'Fungus1_06', gate: 'left1' }, 90), s('wait', { seconds: '3' }),
  sig('in-room-gog'), wait('in-room-steam'),
  s('expectConnected', { others: '1', inRoom: 'true' }),
  s('expectSceneHost', { value: 'true' }, 30),
  s('describeObject', { object: 'Mosquito (2)' }),
  s('expectFsmState', { object: 'Mosquito (2)', fsm: 'Mozzie', states: 'Idle' }, 15),
  sig('squit-ready-gog'), wait('squit-near-steam'),
  s('expectFsmState', { object: 'Mosquito (2)', fsm: 'Mozzie', states: chase }, 20),
  sig('squit-done-gog'), wait('squit-done-steam'),
  // A vine cut by the other player, which this copy also cuts half a second later, as that player's nail would.
  wait('cut-steam'), s('wait', { seconds: '0.5' }), s('cutVine', { object: 'Vine Platform (2)' }),
  s('expectVineLanded', { object: 'Vine Platform (2)' }, 20),
  sig('vine2-done-gog'), wait('vine2-done-steam'),
  // The other way round: this copy cuts first, and the other copy right away, so its platform is still falling
  // when this cut reaches it.
  s('cutVine', { object: 'Vine Platform (6)' }), sig('cut-gog'),
  s('expectVineLanded', { object: 'Vine Platform (6)' }, 20),
  s('wait', { seconds: '3' }), s('expectVineLanded', { object: 'Vine Platform (2)' }, 5),
  sig('vine6-done-gog'), wait('vine6-done-steam'),
  s('expectHeroControl', {}, 10),
  s('expectModLog', { absent: 'true', text: 'Fungus1_06) changed to: False' }),
];

const steam = [
  s('resetSession'), s('waitForMenu'), wait('hosted'),
  s('joinServer', { username: 'Steam', address }, 240), sig('steam-joined'),
  s('expectConnected', { others: '1' }), ...common,
  wait('item-done-gog'),
  wait('in-room-gog'),
  s('resetSceneState', { scene: 'Fungus1_06', ids: 'Vine Platform (2),Vine Platform (6)' }), s('goToScene', { scene: 'Fungus1_06', gate: 'left1' }, 90), s('wait', { seconds: '3' }),
  sig('in-room-steam'),
  s('expectConnected', { others: '1', inRoom: 'true' }),
  wait('squit-ready-gog'),
  s('placeNear', { object: 'Mosquito (2)', beside: '3' }), s('wait', { seconds: '1' }),
  s('describeObject', { object: 'Mosquito (2)' }),
  sig('squit-near-steam'), wait('squit-done-gog'),
  s('placeKnight', { x: '10', y: '18' }), sig('squit-done-steam'),
  s('cutVine', { object: 'Vine Platform (2)' }), sig('cut-steam'),
  s('expectVineLanded', { object: 'Vine Platform (2)' }, 20),
  sig('vine2-done-steam'), wait('vine2-done-gog'),
  wait('cut-gog'), s('cutVine', { object: 'Vine Platform (6)' }),
  s('expectVineLanded', { object: 'Vine Platform (6)' }, 20),
  s('wait', { seconds: '3' }), s('expectVineLanded', { object: 'Vine Platform (2)' }, 5),
  sig('vine6-done-steam'), wait('vine6-done-gog'),
  s('expectHeroControl', {}, 10),
  s('expectModLog', { absent: 'true', text: 'Fungus1_06) changed to: False' }),
];

const write = (file, name, steps) => fs.writeFileSync(file, JSON.stringify({ name, allowInvincible: true, steps }, null, 1) + '\n');
write('gog.json', 'session-fixes-gog', gog);
write('steam.json', 'session-fixes-steam', steam);
fs.writeFileSync('card.json', JSON.stringify({ card: 'session-fixes', cases: [{ id: 'stage1', gog: 'gog.json', steam: 'steam.json' }] }, null, 1) + '\n');
