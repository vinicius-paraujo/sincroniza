import json
from pathlib import Path
import tempfile
import unittest
import zipfile
import flight


class FlightToolTests(unittest.TestCase):
    def fixture(self, root, copy='b' * 32, player=1, incident='c' * 32, session='a' * 32, host=True, x=0):
        header = dict(kind='capture', schema=1, session=session, incident=incident, copy=copy, player=player,
                      peers=[1, 2], capturedUtc='2026-10-26T12:00:00Z')
        body = dict(active=True, x=x, y=0, hp=10 if host else None)
        frame = dict(kind='sample', localTime=100, time=10, uncertainty=.01, scene='room', isHost=host,
                     entityCount=1, truncated=False, entities=[dict(id=0, type='bug', host=body, replica=body)])
        path = Path(root) / f'{incident}-{copy}.flight.jsonl'
        path.write_text(json.dumps(header) + '\n' + json.dumps(frame) + '\n', encoding='utf-8')
        return path

    def test_merge_deduplicates_history_and_does_not_compare_native_health_with_replica_health(self):
        with tempfile.TemporaryDirectory() as root:
            self.fixture(root)
            self.fixture(root, incident='d' * 32)
            self.fixture(root, copy='e' * 32, player=2, host=False)
            report = flight.timeline([root], Path(root) / 'out')
            self.assertEqual(2, report['samples'])
            self.assertEqual([], report['observations'])
            self.assertEqual([], report['incidents'][0]['missing'])
            self.assertEqual([2], report['incidents'][1]['missing'])

    def test_position_difference_is_reported_but_sessions_are_never_mixed(self):
        with tempfile.TemporaryDirectory() as root:
            self.fixture(root)
            self.fixture(root, copy='e' * 32, player=2, host=False, x=100)
            report = flight.timeline([root], Path(root) / 'out')
            self.assertEqual('position-difference', report['observations'][0]['kind'])
            self.fixture(root, copy='e' * 32, player=2, host=False, x=100, session='f' * 32)
            report = flight.timeline([root], Path(root) / 'out')
            self.assertEqual([], report['observations'])

    def test_package_contains_only_captures_and_a_hash_manifest(self):
        with tempfile.TemporaryDirectory() as root:
            self.fixture(root)
            (Path(root) / 'secrets.txt').write_text('never package')
            output = Path(root) / 'out.zip'
            manifest = flight.pack([root], output)
            self.assertEqual(1, len(manifest))
            with zipfile.ZipFile(output) as archive:
                self.assertEqual(2, len(archive.namelist()))
                self.assertNotIn('secrets.txt', archive.namelist())


if __name__ == '__main__':
    unittest.main()
