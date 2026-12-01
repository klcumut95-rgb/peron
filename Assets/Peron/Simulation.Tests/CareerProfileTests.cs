using System;
using System.IO;
using NUnit.Framework;
using Peron.Game;
using UnityEngine;
using UnityEngine.TestTools;

namespace Peron.Simulation.Tests
{
    public class CareerProfileTests
    {
        string _dir, _path;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "peron-profile-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "career-profile.json");
        }

        [TearDown] public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void Profile_Missing_OnlyIstanbul()
        {
            var p = CareerProfile.Load(_path);
            Assert.IsTrue(p.IsUnlocked("istanbul"));
            Assert.IsFalse(p.IsUnlocked("ankara"));
            Assert.IsFalse(p.IsUnlocked("izmir"));
            Assert.IsFalse(p.IsCompleted("istanbul"));
        }

        [Test]
        public void Profile_Corrupt_OnlyIstanbul_ThenRewritten()
        {
            File.WriteAllText(_path, "{ bozuk");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("career profile"));
            var p = CareerProfile.Load(_path);
            Assert.IsTrue(p.IsUnlocked("istanbul"));
            Assert.IsFalse(p.IsUnlocked("ankara"));
            p.MarkCompleted("istanbul");
            Assert.IsTrue(p.Save());
            Assert.IsTrue(CareerProfile.Load(_path).IsCompleted("istanbul"));
        }

        [Test]
        public void Profile_CompleteIstanbul_UnlocksAnkara()
        {
            var p = CareerProfile.Load(_path);
            p.MarkCompleted("istanbul");
            p.MarkCompleted("istanbul");
            Assert.IsTrue(p.Save());
            StringAssert.Contains("\"version\":1", File.ReadAllText(_path).Replace(" ", ""));
            var r = CareerProfile.Load(_path);
            Assert.IsTrue(r.IsUnlocked("ankara"));
            Assert.IsFalse(r.IsUnlocked("izmir"));
            r.MarkCompleted("ankara");
            Assert.IsTrue(r.IsUnlocked("izmir"));
        }
    }
}
