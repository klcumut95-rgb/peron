using System.Collections.Generic;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;

namespace Peron.Presentation.Tests
{
    public class AudioCuesTests
    {
        [Test]
        public void Toasts_ErrorsSoundError_SuccessesPop_InfoSilent()
        {
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(TextKeys.For(CommitResult.NotEnoughMoney)));
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(TextKeys.For(CommitResult.TooFewStops)));
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(TextKeys.For(GeographyIssue.StationInWater)));
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(TextKeys.For(FleetResult.DepotFull)));
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(TextKeys.LockedMode));
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(TextKeys.NoLineHere));
            Assert.AreEqual(Sfx.Error, AudioCues.ForToast(SaveService.FailedKey));
            Assert.AreEqual(Sfx.Pop, AudioCues.ForToast(TextKeys.DepotBuilt));
            Assert.AreEqual(Sfx.Pop, AudioCues.ForToast(TextKeys.VehicleBought));
            Assert.IsNull(AudioCues.ForToast(TextKeys.ModeSelected));
            Assert.IsNull(AudioCues.ForToast(TextKeys.HeadwaySet));
            Assert.IsNull(AudioCues.ForToast(TextKeys.For(FleetResult.Ok)));
            Assert.IsNull(AudioCues.ForToast(null));
        }

        [Test]
        public void Tracker_FirstStepSilent_ThenReportsChanges()
        {
            var q = new ToastQueue();
            q.Push(TextKeys.NoLineHere, null, 0);   // eski bildirim: yeniden çalınmaz
            var t = new AudioCueTracker();
            CollectionAssert.IsEmpty(t.Step(2, q.Visible(0), true));

            CollectionAssert.IsEmpty(t.Step(2, q.Visible(0), true));
            CollectionAssert.AreEqual(new[] { Sfx.Pop }, t.Step(3, q.Visible(0), true), "durak");
            CollectionAssert.IsEmpty(t.Step(0, q.Visible(0), true), "taslak bitti: ses yok");
            CollectionAssert.IsEmpty(t.Step(0, q.Visible(0), false));
            CollectionAssert.AreEqual(new[] { Sfx.Swoosh }, t.Step(0, q.Visible(0), true), "ekran açıldı");

            q.Push(TextKeys.For(CommitResult.NotEnoughMoney), null, 1);
            q.Push(TextKeys.ModeSelected, null, 1);
            CollectionAssert.AreEqual(new[] { Sfx.Error }, t.Step(0, q.Visible(1), true));
            CollectionAssert.IsEmpty(t.Step(0, q.Visible(1), true), "aynı bildirim bir kez");
        }

        [Test]
        public void Tracker_RepeatedErrorToast_PlaysAgain()
        {
            var q = new ToastQueue();
            var t = new AudioCueTracker();
            t.Step(0, q.Visible(0), false);
            string money = TextKeys.For(CommitResult.NotEnoughMoney);
            q.Push(money, null, 0);
            CollectionAssert.AreEqual(new[] { Sfx.Error }, t.Step(0, q.Visible(0), false));
            q.Push(money, null, 1);   // aynı bildirim 3 sn içinde yinelendi (tek satır kalır)
            Assert.AreEqual(1, q.Visible(1).Count);
            CollectionAssert.AreEqual(new[] { Sfx.Error }, t.Step(0, q.Visible(1), false), "ikinci deneme de duyulmalı");
            CollectionAssert.IsEmpty(t.Step(0, q.Visible(1), false));
        }

        [Test]
        public void Story_AllEventsReward()
        {
            foreach (StoryEventKind k in System.Enum.GetValues(typeof(StoryEventKind)))
                Assert.AreEqual(Sfx.Reward, AudioCues.ForStory(k));
        }

        [Test]
        public void Ambient_HumRisesWhenClose_WavesFadeWhenHigh()
        {
            var near = AudioCues.Ambient(800f);
            var far = AudioCues.Ambient(30000f);
            Assert.Greater(near.hum, far.hum);
            Assert.Greater(near.waves, far.waves);
            Assert.That(near.hum, Is.InRange(0f, 1f));
            Assert.That(far.waves, Is.InRange(0f, 1f));
        }
    }
}
