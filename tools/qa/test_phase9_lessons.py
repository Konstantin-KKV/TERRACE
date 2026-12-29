import unittest

from phase9_lessons import observe


def event(action, step=0, ms=0):
    return f'P9 LESSON career {action} step={step} ms={ms} clicks=0 keys=0 presses=0 returns=0\n'


class Lessons(unittest.TestCase):
    def test_partial_and_resume(self):
        log = event('Start') + event('Progress',1,27) + event('Saved',1,40) + event('ExitIncomplete',1,45)
        log += event('Opening') + event('Restored',1,20) + event('Interrupted',1,35)
        first, second = observe(log)
        self.assertEqual((first['completed'], first['progress'], second['recovered']), (0,1,1))

    def test_bad_resume(self):
        self.assertEqual(list(observe(event('Opening') + event('Unavailable') + event('ExitIncomplete')))[0]['saved'], 0)
        with self.assertRaises(ValueError):
            list(observe(event('Opening') + event('Unavailable') + event('Saved') + event('ExitIncomplete')))

    def test_reject_gaps_unsafe_fields_and_incomplete_output(self):
        for suffix in [event('Progress',2),event('Saved',0,12)+event('ExitIncomplete',0,3),
                       event('MissedPrint')*2,event('Saved').rstrip()+' name=extra\n', '']:
            with self.assertRaises(ValueError):
                list(observe(event('Start') + suffix + event('ExitIncomplete')))


if __name__ == '__main__':
    unittest.main()
