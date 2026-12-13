using System.Linq;
using NUnit.Framework;
using PlayEarnSdk;

namespace PlayEarnUnitTests
{
    public class LinkedCaptureTests
    {
        const string Begin = "/v1/sdk/sign-in", Poll = "/v1/sdk/sign-in/poll", Out = "/v1/sdk/sign-out", Pair = "/v1/sdk/capture/pair", Capture = "/v1/sdk/capture/events";
        const string Request = "{\"pollToken\":\"poll\",\"code\":\"ABC0123456\",\"verificationUrl\":\"https://pay.example/connect\",\"expiresAt\":\"2026-12-12T00:00:00Z\",\"intervalSeconds\":3}";
        const string Session = "{\"playerId\":\"verified\",\"tokens\":{\"accessToken\":\"linked\",\"refreshToken\":\"rotate\"}}";
        const string CaptureSession = "{\"runId\":\"run\",\"accessToken\":\"capture\"}";

        static Harness Linked() => Harness.Started(o => o.Mode = PlayEarnMode.Linked);
        static Harness Capturing() => Harness.Started(o => o.Mode = PlayEarnMode.Capture);

        static void Connect(Harness h)
        {
            h.Platform.Reply(Begin, Answer.Of(200, Request));
            h.Platform.Reply(Poll, Answer.Of(200, Session));
            var request = h.Run(h.Client.BeginSignIn());
            Assert.That(request.Error, Is.Null);
            Assert.That(request.Code, Is.EqualTo("ABC0123456"));
            Assert.That(request.IntervalSeconds, Is.EqualTo(3));
            Assert.That(request.VerificationUrl, Is.EqualTo("https://pay.example/connect"));
            Assert.That(request.ExpiresAt, Is.EqualTo("2026-12-12T00:00:00Z"));
            Assert.That(h.Run(h.Client.CompleteSignIn()), Is.Null);
            Assert.That(h.Client.PlayerId, Is.EqualTo("verified"));
        }

        [Test]
        public void OnlyVerifiedSessionsCanTrackAndSignOutClearsQueuedEvents()
        {
            var h = Linked();
            Assert.That(h.Client.Track("guest"), Is.Null);
            h.Client.Persist();
            h.Client.StopTestCapture();
            Assert.That(h.Platform.Saves, Is.Zero);
            Assert.That(h.Run(h.Client.CompleteSignIn()), Is.EqualTo("invalid_session_state"));
            Assert.That(h.Run(h.Client.Rewards()).Error, Is.EqualTo("invalid_session_state"));
            Assert.That(h.Run(h.Client.SignOut()), Is.Null);
            Connect(h);
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.EqualTo("invalid_session_state"));
            Assert.That(h.Run(h.Client.CompleteSignIn()), Is.EqualTo("invalid_session_state"));
            h.Track(1);
            Assert.That(h.Run(h.Client.Flush()), Is.Null);
            Assert.That(h.Events.Single().Header("Authorization"), Is.EqualTo("Bearer linked"));
            h.Track(1);
            h.Client.Persist();
            Assert.That(h.Platform.Store.Keys.Single(), Is.EqualTo(Harness.QueueKey + ".verified.verified"));
            h.Platform.Reply(Out, Answer.Of(204));
            Assert.That(h.Run(h.Client.SignOut()), Is.Null);
            Assert.That(h.Platform.RequestsTo(Out).Single().Json["refreshToken"].ToString(), Is.EqualTo("rotate"));
            Assert.That(h.Client.PlayerId, Is.Null);
            Assert.That(h.Client.Queued, Is.Zero);
            Assert.That(h.Client.Track("signed.out"), Is.Null);
        }

        [Test]
        public void ARestartRestoresOnlyEventsBelongingToTheVerifiedPlayer()
        {
            var h = Linked();
            Connect(h);
            var ids = h.Track(1);
            h.Client.Persist();
            h.Client.Stop();

            var restored = Harness.Started(o => o.Mode = PlayEarnMode.Linked, new ScriptedPlatform(h.Platform.Store));
            Assert.That(restored.Client.Queued, Is.Zero);
            restored.Platform.Reply(Begin, Answer.Of(200, Request));
            restored.Platform.Reply(Poll, Answer.Of(200, Session.Replace("verified", "another-player")));
            Assert.That(restored.Run(restored.Client.BeginSignIn()).Error, Is.Null);
            Assert.That(restored.Run(restored.Client.CompleteSignIn()), Is.Null);
            Assert.That(restored.Client.Queued, Is.Zero);
            restored.Client.Stop();

            var original = Harness.Started(o => o.Mode = PlayEarnMode.Linked, new ScriptedPlatform(h.Platform.Store));
            Connect(original);
            Assert.That(original.Client.Queued, Is.EqualTo(1));
            Assert.That(original.Run(original.Client.Flush()), Is.Null);
            Assert.That(original.SentIds, Is.EqualTo(ids));
        }

        [Test]
        public void PendingApprovalAndServerFailuresReachTheGame()
        {
            var h = Linked();
            h.Platform.Reply(Begin, Answer.Code(429, "rate_limited"), Answer.Of(200, Request));
            h.Platform.Reply(Poll, Answer.Code(409, "authorization_pending"), Answer.Of(200, "{}"));
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.EqualTo("rate_limited"));
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.Null);
            Assert.That(h.Run(h.Client.CompleteSignIn()), Is.EqualTo("authorization_pending"));
            Assert.That(h.Run(h.Client.CompleteSignIn()), Is.EqualTo("invalid_session_answer"));
            Connect(h);
            h.Platform.Reply(Out, Answer.Code(500, "internal"));
            Assert.That(h.Run(h.Client.SignOut()), Is.EqualTo("internal"));
            Assert.That(h.Client.PlayerId, Is.Null);
        }

        [Test]
        public void AnUnsupportedLinkedClientCannotStartAnotherSession()
        {
            var h = Linked();
            h.Platform.Reply(Begin, Answer.Code(426, "sdk_upgrade_required"));
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.EqualTo("sdk_upgrade_required"));
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.EqualTo("invalid_session_state"));
        }

        [Test]
        public void CaptureHasItsOwnRouteAndLosesAccessOnExpiry()
        {
            var h = Capturing();
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.EqualTo("invalid_session_state"));
            Assert.That(h.Run(h.Client.StartTestCapture(" ")), Is.EqualTo("invalid_input"));
            h.Platform.Reply(Pair, Answer.Code(401, "unauthorized"), Answer.Of(200, "{}"), Answer.Of(200, CaptureSession));
            Assert.That(h.Run(h.Client.StartTestCapture("code")), Is.EqualTo("unauthorized"));
            Assert.That(h.Run(h.Client.StartTestCapture("code")), Is.EqualTo("invalid_session_answer"));
            Assert.That(h.Run(h.Client.StartTestCapture(" code ")), Is.Null);
            Assert.That(h.Run(h.Client.StartTestCapture("code")), Is.EqualTo("invalid_session_state"));
            Assert.That(h.Run(h.Client.Rewards()).Error, Is.EqualTo("invalid_session_state"));
            Assert.That(h.Platform.RequestsTo(Pair).Last().Json["code"].ToString(), Is.EqualTo("code"));
            h.Platform.Reply(Capture, Answer.Results("accepted"), Answer.Code(401, "unauthorized"));
            h.Track(1);
            h.Client.Persist();
            Assert.That(h.Platform.Saves, Is.Zero);
            Assert.That(h.Run(h.Client.Flush()), Is.Null);
            Assert.That(h.Platform.RequestsTo(Capture).Single().Header("Authorization"), Is.EqualTo("Bearer capture"));
            h.Track(1);
            Assert.That(h.Run(h.Client.Flush()), Is.EqualTo("unauthorized"));
            Assert.That(h.Client.Track("expired"), Is.Null);
            Assert.That(h.Events, Is.Empty);
        }

        [TestCase(PlayEarnMode.Linked)]
        [TestCase(PlayEarnMode.Capture)]
        public void StoppingDuringPairingOrSignInLeavesTheSdkWithoutASession(PlayEarnMode mode)
        {
            var h = Harness.Started(o => o.Mode = mode);
            if (mode == PlayEarnMode.Linked)
            {
                var begin = h.Platform.Hold(Begin);
                var requested = h.Client.BeginSignIn();
                Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.EqualTo("invalid_session_state"));
                h.Client.Enabled = false;
                begin.Release(Answer.Of(200, Request));
                Assert.That(h.Run(requested).Error, Is.EqualTo("disabled"));
            }
            else
            {
                var pair = h.Platform.Hold(Pair);
                var requested = h.Client.StartTestCapture("code");
                h.Client.StopTestCapture();
                h.Client.Enabled = false;
                pair.Release(Answer.Of(200, CaptureSession));
                Assert.That(h.Run(requested), Is.EqualTo("disabled"));
            }
        }

        [Test]
        public void TurningOffDuringApprovalDiscardsTheReturnedSession()
        {
            var h = Linked();
            h.Platform.Reply(Begin, Answer.Of(200, Request));
            Assert.That(h.Run(h.Client.BeginSignIn()).Error, Is.Null);
            var poll = h.Platform.Hold(Poll);
            var checking = h.Client.CompleteSignIn();
            h.Client.Enabled = false;
            poll.Release(Answer.Of(200, Session));
            Assert.That(h.Run(checking), Is.EqualTo("disabled"));
        }

        [Test]
        public void UnauthorizedSessionRefreshDoesNotBecomeAGuest()
        {
            var h = Linked();
            Connect(h);
            h.Track(1);
            h.Platform.Reply(Paths.Rewards, Answer.Code(401, "unauthorized"));
            h.Platform.Reply(Paths.Refresh, Answer.Code(401, "unauthorized"));
            Assert.That(h.Run(h.Client.Rewards()).Error, Is.EqualTo("unauthorized"));
            Assert.That(h.Client.PlayerId, Is.Null);
            Assert.That(h.Platform.RequestsTo(Paths.Guest), Is.Empty);
            var saved = Harness.QueueKey + ".verified.verified";
            Assert.That(h.Platform.Store[saved], Is.Not.Empty);
            Assert.That(h.Run(h.Client.SignOut()), Is.Null);
            Assert.That(h.Platform.Store[saved], Is.Empty);
        }

        [Test]
        public void SignOutWhileRefreshingDiscardsTheRotatedSession()
        {
            var h = Linked();
            Connect(h);
            h.Platform.Reply(Paths.Rewards, Answer.Code(401, "unauthorized"));
            var refresh = h.Platform.Hold(Paths.Refresh);
            var rewards = h.Client.Rewards();
            h.Platform.Reply(Out, Answer.Of(204));
            Assert.That(h.Run(h.Client.SignOut()), Is.Null);
            refresh.Release(Answer.Of(200, Session));
            Assert.That(h.Run(rewards).Error, Is.EqualTo("invalid_session_state"));
            Assert.That(h.Client.PlayerId, Is.Null);
        }

        [Test]
        public void SignOutDuringAnInFlightRewardRequestInvalidatesTheResponse()
        {
            var h = Linked();
            Connect(h);
            var reading = h.Platform.Hold(Paths.Rewards);
            var rewards = h.Client.Rewards();
            h.Platform.Reply(Out, Answer.Of(204));
            Assert.That(h.Run(h.Client.SignOut()), Is.Null);
            reading.Release(Answer.Of(200, "{\"mode\":\"points\"}"));
            Assert.That(h.Run(rewards).Error, Is.EqualTo("invalid_session_state"));
        }
    }
}
