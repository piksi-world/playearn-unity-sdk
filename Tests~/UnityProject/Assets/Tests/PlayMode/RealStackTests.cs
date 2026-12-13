using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlayEarnSdk;
using UnityEngine.TestTools;

namespace PlayEarnSdkTests
{
    [Timeout(90000)]
    public sealed class RealStackTests
    {
        string api, key;

        [UnitySetUp]
        public IEnumerator ReadStack()
        {
            yield return Sdk.Reset();
            api = Environment.GetEnvironmentVariable("PLAYEARN_API");
            key = Environment.GetEnvironmentVariable("PLAYEARN_KEY");
            if (!string.IsNullOrEmpty(key)) Sdk.ClearPrefs(key);
        }

        [UnityTearDown]
        public IEnumerator Clean()
        {
            yield return Sdk.Reset();
            if (!string.IsNullOrEmpty(key)) Sdk.ClearPrefs(key);
        }

        [UnityTest]
        public IEnumerator AGuestTracksFlushesAndReadsRewardsOnTheLocalStack()
        {
            if (string.IsNullOrEmpty(api) || string.IsNullOrEmpty(key)) Assert.Ignore("set PLAYEARN_API and PLAYEARN_KEY to run against the real stack");

            PlayEarn.Init(key, new PlayEarnOptions { ApiUrl = api, Debug = true });
            yield return Sdk.Until(() => PlayEarn.PlayerId != null, 20f);
            Assert.IsNotNull(PlayEarn.PlayerId, "no guest player from " + api);
            var acceptedBefore = PlayEarn.Stats.Accepted;

            var id = PlayEarn.Track("unity_editor_check", new Dictionary<string, object> { ["suite"] = "editor-playmode", ["level"] = 1 });
            Assert.IsNotNull(id);
            var flush = PlayEarn.Flush();
            yield return Sdk.Until(() => flush.IsCompleted, 30f);
            Assert.IsNull(Sdk.Done(flush, "Flush"));
            Assert.AreEqual(acceptedBefore + 1, PlayEarn.Stats.Accepted);
            Assert.AreEqual(0, PlayEarn.Queued);

            var asking = PlayEarn.GetRewards();
            yield return Sdk.Until(() => asking.IsCompleted, 30f);
            var rewards = Sdk.Done(asking, "GetRewards");
            Assert.IsNull(rewards.Error);
            Assert.IsTrue(rewards.IsGuest);
            Assert.IsNotNull(rewards.Mode);
        }
    }
}
