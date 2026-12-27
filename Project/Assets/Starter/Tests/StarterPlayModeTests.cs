using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PuzzleKit.Starter.Tests
{
    public sealed class StarterPlayModeTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [UnityTest]
        public IEnumerator UIButtonJuice_IgnoresNonInteractableClicks_AndPreservesBaseScale() => UniTask.ToCoroutine(async () =>
        {
            GameObject buttonGo = new GameObject("JuiceButton", typeof(RectTransform), typeof(Image), typeof(Button));
            _createdObjects.Add(buttonGo);

            Vector3 baseScale = new Vector3(1.5f, 1.5f, 1f);
            buttonGo.transform.localScale = baseScale;

            Button button = buttonGo.GetComponent<Button>();
            UIButtonJuice juice = buttonGo.AddComponent<UIButtonJuice>();

            int clickSoundCount = 0;
            juice.OnPlayClickSound = _ => clickSoundCount++;

            PointerEventData pointer = new PointerEventData(null) { pointerId = 1 };

            button.interactable = false;
            juice.OnPointerDown(pointer);
            juice.OnPointerUp(pointer);
            juice.OnPointerClick(pointer);

            Assert.AreEqual(0, clickSoundCount);
            Assert.AreEqual(baseScale, buttonGo.transform.localScale);

            button.interactable = true;
            juice.OnPointerDown(pointer);
            await UniTask.Delay(120, ignoreTimeScale: true);

            Assert.Less(buttonGo.transform.localScale.x, baseScale.x);
            Assert.Greater(buttonGo.transform.localScale.x, 1.2f);

            juice.OnPointerUp(pointer);
            juice.OnPointerClick(pointer);
            Assert.AreEqual(1, clickSoundCount);

            await UniTask.Delay(250, ignoreTimeScale: true);
            Assert.Less(Vector3.Distance(buttonGo.transform.localScale, baseScale), 0.02f);
        });

        [UnityTest]
        public IEnumerator UIButtonJuice_DisabledWhilePressed_ReleasesScaleAndAcceptsSubsequentTaps() => UniTask.ToCoroutine(async () =>
        {
            GameObject buttonGo = new GameObject("DisabledWhilePressedButton", typeof(RectTransform), typeof(Image), typeof(Button));
            _createdObjects.Add(buttonGo);

            Vector3 baseScale = new Vector3(1.2f, 1.2f, 1f);
            buttonGo.transform.localScale = baseScale;

            Button button = buttonGo.GetComponent<Button>();
            UIButtonJuice juice = buttonGo.AddComponent<UIButtonJuice>();

            int clickSoundCount = 0;
            juice.OnPlayClickSound = _ => clickSoundCount++;

            PointerEventData rightPointer = new PointerEventData(null)
            {
                pointerId = 10,
                button = PointerEventData.InputButton.Right
            };

            juice.OnPointerDown(rightPointer);
            juice.OnPointerUp(rightPointer);
            juice.OnPointerClick(rightPointer);
            Assert.AreEqual(0, clickSoundCount);
            Assert.AreEqual(baseScale, buttonGo.transform.localScale);

            PointerEventData firstPointer = new PointerEventData(null)
            {
                pointerId = 1,
                button = PointerEventData.InputButton.Left
            };

            juice.OnPointerDown(firstPointer);
            await UniTask.Delay(120, ignoreTimeScale: true);
            Assert.Less(buttonGo.transform.localScale.x, baseScale.x);

            button.interactable = false;
            juice.OnPointerUp(firstPointer);
            juice.OnPointerClick(firstPointer);
            Assert.AreEqual(0, clickSoundCount);

            await UniTask.Delay(250, ignoreTimeScale: true);
            Assert.Less(Vector3.Distance(buttonGo.transform.localScale, baseScale), 0.02f);

            button.interactable = true;
            PointerEventData secondPointer = new PointerEventData(null)
            {
                pointerId = 2,
                button = PointerEventData.InputButton.Left
            };

            juice.OnPointerDown(secondPointer);
            await UniTask.Delay(120, ignoreTimeScale: true);
            Assert.Less(buttonGo.transform.localScale.x, baseScale.x);

            juice.OnPointerUp(secondPointer);
            juice.OnPointerClick(secondPointer);
            Assert.AreEqual(1, clickSoundCount);

            await UniTask.Delay(250, ignoreTimeScale: true);
            Assert.Less(Vector3.Distance(buttonGo.transform.localScale, baseScale), 0.02f);
        });

#if UNITY_EDITOR
        [Test]
        public void PuzzleKitAudioMixer_ExposesMasterMusicAndSfxVolumeParameters()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Starter/Audio/PuzzleKitAudioMixer.mixer");
            Assert.IsNotNull(mixer);

            try
            {
                Assert.IsTrue(mixer.SetFloat("MasterVolume", -10f));
                Assert.IsTrue(mixer.SetFloat("MusicVolume", -12f));
                Assert.IsTrue(mixer.SetFloat("SfxVolume", -14f));
            }
            finally
            {
                mixer.ClearFloat("MasterVolume");
                mixer.ClearFloat("MusicVolume");
                mixer.ClearFloat("SfxVolume");
            }
        }
#endif
    }
}
