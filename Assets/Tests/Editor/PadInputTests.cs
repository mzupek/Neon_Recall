using NUnit.Framework;
using UnityEngine;
using NeonRecall.Shell;

namespace NeonRecall.Tests.EditMode
{
    public class PadInputTests
    {
        private GameObject _go;
        private PadInput _pad;
        private int _last;
        private int _count;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            InputContextService.ResetForTests();
            InputContextService.SetContext(InputContext.Battle);
            _go = new GameObject("PadInputTest");
            _pad = _go.AddComponent<PadInput>();
            _last = -1;
            _count = 0;
            _pad.OnPadPressed.AddListener(v =>
            {
                _last = v;
                _count++;
            });
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            InputContextService.ResetForTests();
            if (_go != null) Object.DestroyImmediate(_go);
        }

        [Test]
        public void RaisePadPressed_HonorsEnableGate()
        {
            _pad.SetInputEnabled(false);
            _pad.RaisePadPressed(5);
            Assert.AreEqual(0, _count);

            _pad.SetInputEnabled(true);
            _pad.RaisePadPressed(5);
            Assert.AreEqual(1, _count);
            Assert.AreEqual(5, _last);
        }

        [Test]
        public void RaisePadPressed_BlockedWhenPausedTimeScale()
        {
            Time.timeScale = 0f;
            _pad.RaisePadPressed(3);
            Assert.AreEqual(0, _count);
        }

        [Test]
        public void RaisePadPressed_BlockedOutsideBattleContext()
        {
            InputContextService.SetContext(InputContext.Menu);
            _pad.RaisePadPressed(1);
            Assert.AreEqual(0, _count);

            InputContextService.SetContext(InputContext.Battle);
            _pad.RaisePadPressed(1);
            Assert.AreEqual(1, _count);
        }
    }
}
