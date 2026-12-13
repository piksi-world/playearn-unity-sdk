using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PlayEarnSdk;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlayEarnSdkTests
{
    public static class Sdk
    {
        public const string HostName = "PlayEarn";

        public static List<GameObject> Hosts() =>
            Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g != null && g.name == HostName && g.scene.IsValid()).ToList();

        public static GameObject Host() => Hosts().Single();

        public static IEnumerator Reset()
        {
            foreach (var host in Hosts()) Object.Destroy(host);
            yield return null;
            PlayEarn.SetEnabled(true);
            Time.timeScale = 1;
        }

        public static void ClearPrefs(string apiKey)
        {
            PlayerPrefs.DeleteKey("playearn.session." + apiKey);
            PlayerPrefs.DeleteKey("playearn.queue." + apiKey);
            PlayerPrefs.Save();
        }

        public static IEnumerator Until(Func<bool> done, float seconds = 10f)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        public static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        public static IEnumerator Seconds(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        public static T Done<T>(Task<T> task, string what)
        {
            Assert.IsTrue(task.IsCompleted, what + " did not finish in time");
            Assert.IsFalse(task.IsFaulted, what + " faulted");
            return task.Result;
        }
    }

    public abstract class ScriptedTest
    {
        protected ScriptedServer server;
        protected string apiKey;

        protected string SessionKey => "playearn.session." + apiKey;
        protected string QueueKey => "playearn.queue." + apiKey;

        [UnitySetUp]
        public IEnumerator StartServer()
        {
            yield return Sdk.Reset();
            apiKey = "pe_pk_test_editor_" + Guid.NewGuid().ToString("N");
            Sdk.ClearPrefs(apiKey);
            server = new ScriptedServer();
        }

        [UnityTearDown]
        public IEnumerator StopServer()
        {
            yield return Sdk.Reset();
            server?.Dispose();
            yield return Sdk.Frames(3);
            Sdk.ClearPrefs(apiKey);
        }

        protected PlayEarnOptions Options(int flushAt = 20, int flushIntervalMs = 60000, int retryBaseMs = 1) =>
            new PlayEarnOptions { ApiUrl = server.Url, FlushAt = flushAt, FlushIntervalMs = flushIntervalMs, RetryBaseMs = retryBaseMs, Debug = true };

        protected IEnumerator Started(PlayEarnOptions options = null, string playerId = "player-1")
        {
            PlayEarn.Init(apiKey, options ?? Options());
            yield return Sdk.Until(() => PlayEarn.PlayerId == playerId);
            Assert.AreEqual(playerId, PlayEarn.PlayerId, "Init did not get a session");
        }

        protected IEnumerator Finish<T>(Task<T> task, float seconds = 10f)
        {
            yield return Sdk.Until(() => task.IsCompleted, seconds);
        }

        protected string Prefs(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
    }
}
