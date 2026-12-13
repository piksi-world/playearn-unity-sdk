using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PlayEarnSdk;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlayEarnSdkTests
{
    public sealed class EditModeTests
    {
        const string ApiKey = "pe_pk_test_editor_editmode";

        [Serializable]
        sealed class PackageManifest
        {
            public string name;
            public string version;
        }

        [SetUp]
        public void ClearPrefsBefore() => ClearPrefs();

        [TearDown]
        public void ClearPrefsAfter() => ClearPrefs();

        static void ClearPrefs()
        {
            PlayerPrefs.DeleteKey("playearn.session." + ApiKey);
            PlayerPrefs.DeleteKey("playearn.queue." + ApiKey);
            PlayerPrefs.Save();
        }

        static int Hosts() => Resources.FindObjectsOfTypeAll<GameObject>().Count(g => g.name == "PlayEarn");

        static T Now<T>(Task<T> task)
        {
            Assert.IsTrue(task.IsCompleted, "the task did not complete at once");
            Assert.IsFalse(task.IsFaulted);
            return task.Result;
        }

        [Test]
        public void InitOutsidePlayModeCreatesNoGameObjectAndNoSession()
        {
            Assert.IsFalse(Application.isPlaying);
            LogAssert.Expect(LogType.Log, "[PlayEarn] Init works only in Play Mode or a player");

            PlayEarn.Init(ApiKey, new PlayEarnOptions { ApiUrl = "http://127.0.0.1:9", Debug = true });

            Assert.AreEqual(0, Hosts());
            Assert.IsNull(PlayEarn.PlayerId);
            Assert.AreEqual(0, PlayEarn.Queued);
            Assert.IsNull(PlayEarn.Track("edit_mode"));
            Assert.AreEqual("not_started", Now(PlayEarn.Flush()));
            Assert.IsFalse(PlayerPrefs.HasKey("playearn.session." + ApiKey));
        }

        [Test]
        public void EveryCallBeforeInitReturnsNotStartedWithoutThrowing()
        {
            Assert.IsNull(PlayEarn.PlayerId);
            Assert.AreEqual(0, PlayEarn.Queued);
            var stats = PlayEarn.Stats;
            Assert.IsNotNull(stats);
            Assert.AreEqual(0, stats.Accepted + stats.Duplicate + stats.Rejected + stats.Retry);
            Assert.IsNull(PlayEarn.Track("before_init"));
            Assert.IsNull(PlayEarn.Track("before_init", new System.Collections.Generic.Dictionary<string, object> { ["k"] = 1 }));
            Assert.AreEqual("not_started", Now(PlayEarn.Flush()));

            var rewards = Now(PlayEarn.GetRewards());
            Assert.AreEqual("not_started", rewards.Error);
            Assert.IsNull(rewards.Mode);
            var link = Now(PlayEarn.GetPortalLink());
            Assert.AreEqual("not_started", link.Error);
            Assert.IsNull(link.Url);
            Assert.AreEqual("not_started", Now(PlayEarn.SpendPoints("50", "shop.sword", "order-1")).Error);
            Assert.AreEqual("not_started", Now(PlayEarn.SpendPoints("bad", null, "")).Error);

            Assert.DoesNotThrow(() => PlayEarn.SetEnabled(false));
            Assert.DoesNotThrow(() => PlayEarn.SetEnabled(true));
            Assert.DoesNotThrow(PlayEarn.OpenPortal);
            Assert.AreEqual(0, Hosts());
        }

        [Test]
        public void SdkVersionMatchesThePackageJson()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PlayEarn).Assembly);
            Assert.IsNotNull(info, "PlayEarn.Unity is not in a package");
            Assert.AreEqual("com.playearn.sdk", info.name);
            var manifest = JsonUtility.FromJson<PackageManifest>(File.ReadAllText(Path.Combine(info.resolvedPath, "package.json")));

            Assert.AreEqual("com.playearn.sdk", manifest.name);
            StringAssert.IsMatch(@"^\d+\.\d+\.\d+$", PlayEarn.SdkVersion);
            Assert.AreEqual(manifest.version, PlayEarn.SdkVersion);
            Assert.AreEqual(info.version, PlayEarn.SdkVersion);
        }
    }
}
