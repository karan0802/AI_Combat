using System.Collections;
using CrossReality.App;
using CrossReality.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CrossReality.Tests.PlayMode
{
    /// <summary>
    /// Runs matches inside the engine. Unity fails a test on any logged error or exception.
    /// </summary>
    public sealed class MatchSmokeTests
    {
        private MatchDriver _driver;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_driver != null) Object.Destroy(_driver.gameObject);
        }

        [UnityTest]
        public IEnumerator BotMatchFinishesBeforeTheTimeLimit()
        {
            _driver = MatchDriver.Create(DriverKind.Bot, DriverKind.Bot);
            Time.timeScale = 20f;
            while (_driver.Match.Result == MatchResult.Running) yield return new WaitForFixedUpdate();
            Assert.Less(_driver.Match.Tick, CombatRules.MatchTicks);
        }

        [UnityTest]
        public IEnumerator UntrainedAgentRunsAgainstBot()
        {
            _driver = MatchDriver.Create(DriverKind.Bot, DriverKind.Agent);
            yield return RunTicks(100);
            var gap = _driver.Match.GetFighter(0).Position - _driver.Match.GetFighter(1).Position;
            Assert.Less(gap.Length(), 2f);
        }

        private IEnumerator RunTicks(int ticks)
        {
            Time.timeScale = 10f;
            for (var i = 0; i < ticks; i++) yield return new WaitForFixedUpdate();
            Assert.GreaterOrEqual(_driver.Match.Tick, ticks - 1);
        }
    }
}
