using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    public sealed class VoyageAudioTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator PortAndSeaStartTheirOwnAmbienceWithCreaksAtBothSidesOfTheBoat()
        {
            yield return StartNewGame();
            var port = SceneComponent<HomePortController>();
            var portAmbience = FindLoop(port, "amb_port_quiet");
            Assert.AreEqual("Ambience", portAmbience.outputAudioMixerGroup.name);
            var mixer = portAmbience.outputAudioMixerGroup.audioMixer;
            foreach (var volume in new[] { "MusicVolume", "AmbienceVolume", "EffectsVolume", "InterfaceVolume" })
                Assert.IsTrue(mixer.GetFloat(volume, out _), $"Mixer parameter {volume} is unavailable");
            var portMusic = FindLoop(port, "mus_port_theme");
            Assert.AreEqual("Music", portMusic.outputAudioMixerGroup.name);
            Assert.IsTrue(SceneComponent<AudioListener>().isActiveAndEnabled);
            yield return WaitFor(() => portAmbience.isPlaying && portMusic.isPlaying, "Port loops did not start");

            port.Depart();
            yield return WaitForScene(GameScenes.SEA);
            Assert.IsFalse(portAmbience.isPlaying, "Port ambience stops at departure");
            var voyage = SceneComponent<VoyageAudio>();
            var ocean = FindLoop(voyage, "amb_common_ocean");
            var shore = FindLoop(voyage, "amb_shore_waves");
            Assert.AreEqual("Ambience", ocean.outputAudioMixerGroup.name);
            Assert.AreEqual("Ambience", shore.outputAudioMixerGroup.name);
            var seaMusic = FindLoop(voyage, "mus_sea_theme");
            Assert.AreEqual("Music", seaMusic.outputAudioMixerGroup.name);
            yield return WaitFor(() => ocean.isPlaying && shore.isPlaying && seaMusic.isPlaying, "Sea loops did not start at departure");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(ocean.volume, Is.EqualTo(0.018f).Within(0.0001f));
            AssertCreakSource(voyage.transform.Find("Port Creak"), -1);
            AssertCreakSource(voyage.transform.Find("Starboard Creak"), 1);

            var pursuitMusic = FindLoop(voyage, "mus_spirit_theme_02");
            Assert.AreSame(seaMusic.outputAudioMixerGroup, pursuitMusic.outputAudioMixerGroup);
            Assert.IsFalse(pursuitMusic.isPlaying);
            while (App.Session.Cargo.Count < App.Session.Cargo.Capacity)
                Assert.IsTrue(App.Session.CatchFish(FishCargo.AzureFish));
            yield return WaitFor(() => pursuitMusic.isPlaying && !seaMusic.isPlaying,
                "The approaching spirit must replace the sea theme");
        }

        [UnityTest]
        public IEnumerator MilestoneCuesPlayOnTheMusicChannelAfterSuccessfulActions()
        {
            yield return StartNewGame();
            var port = SceneComponent<HomePortController>();
            var cue = App.GetComponent<AudioSource>();
            Assert.AreEqual("Music", cue.outputAudioMixerGroup.name);
            Assert.IsFalse(cue.loop);
            Assert.IsFalse(port.DeliverContract());
            Assert.IsNull(cue.clip);

            App.Session.CheatCoins(10000);
            Assert.IsTrue(port.BuyUpgrade());
            Assert.AreEqual("mus_upgrade_sting", cue.clip.name);
            App.Session.Contract.Restore(FishContract.StageCount - 1, FishContractState.Active);
            App.Session.CheatCompleteContract();
            Assert.IsTrue(port.DeliverContract());
            Assert.AreEqual("mus_victory_sting", cue.clip.name);
            Assert.IsFalse(port.DeliverContract());

            port.Depart();
            yield return WaitForScene(GameScenes.SEA);
            SceneComponent<SecondCatch.Boat.BoatHealth>().TakeDamage(1000f);
            Assert.AreEqual("mus_game_over_sting", cue.clip.name);

            Assert.IsTrue(App.StartTutorial());
            yield return WaitForScene(GameScenes.TUTORIAL);
            Assert.AreEqual("mus_tutorial_sting", cue.clip.name);
        }

        private static void AssertCreakSource(Transform emitter, int side)
        {
            Assert.IsNotNull(emitter);
            Assert.Greater(emitter.localPosition.x * side, 0f);
            var source = emitter.GetComponent<AudioSource>();
            Assert.AreEqual(1f, source.spatialBlend);
            Assert.AreEqual("Ambience", source.outputAudioMixerGroup.name);
        }

        private static AudioSource FindLoop(Component owner, string name)
        {
            var source = owner.GetComponents<AudioSource>().SingleOrDefault(audio => audio.loop && audio.clip?.name == name);
            Assert.IsNotNull(source, name);
            return source;
        }
    }
}
