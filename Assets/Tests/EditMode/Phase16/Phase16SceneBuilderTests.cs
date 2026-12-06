using System;
using System.IO;
using System.Linq;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Economy;
using AnimalCafe.UI.Components;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AnimalCafe.Tests.EditMode.Phase16
{
    public sealed class Phase16SceneBuilderTests
    {
        const string Validation = "Assets/Scenes/Validation/Phase16Economy.unity";
        const string Main = "Assets/Scenes/MainCafe.unity";
        const string Menu = "Tools/AnimalCafe/Phase 16/";
        SceneSetup[] setup;

        [SetUp] public void OpenEmpty()
        {
            setup = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown] public void Restore()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReinstallKeepsOneWiredHudAndOriginalDaySettings(bool validation)
        {
            var path = validation ? Validation : Main;
            var menu = Menu + (validation ? "Create Economy Validation Scene" : "Install Economy in MainCafe");
            Assert.That(EditorApplication.ExecuteMenuItem(menu), Is.True, "P16 installer menu must be registered");
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var owner = All<CafeLoopController>(scene).Single();
            var status = All<EconomyStatusView>(scene).Single();
            var report = All<DailyReportView>(scene).Single();
            var firstInstall = File.ReadAllBytes(path);
            Assert.That(EditorApplication.ExecuteMenuItem(menu), Is.True);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(firstInstall), "Repeat install changed the saved bytes of " + path);
            Assert.That(All<EconomyStatusView>(scene).Single(), Is.SameAs(status));
            Assert.That(All<DailyReportView>(scene).Single(), Is.SameAs(report));
            var ownerData = new SerializedObject(owner);
            Assert.That(ownerData.FindProperty("enableEconomy").boolValue, Is.True);
            Assert.That(ownerData.FindProperty("initialCoins").longValue, Is.Zero);
            Assert.That(ownerData.FindProperty("coffeePrice").longValue, Is.EqualTo(10));
            var cycle = new SerializedObject(All<BusinessDayController>(scene).Single());
            Assert.That(cycle.FindProperty("validationMode").boolValue, Is.EqualTo(validation));
            Assert.That(cycle.FindProperty("openSeconds").doubleValue, Is.EqualTo(validation ? 60 : 28800));
            Assert.That(cycle.FindProperty("restSeconds").doubleValue, Is.EqualTo(validation ? 15 : 7200));
            var view = new SerializedObject(report);
            Assert.That(view.FindProperty("owner").objectReferenceValue, Is.SameAs(owner));
            Assert.That(new SerializedObject(status).FindProperty("owner").objectReferenceValue, Is.SameAs(owner));
            var panel = (GameObject)view.FindProperty("panel").objectReferenceValue;
            Assert.That(panel.activeSelf, Is.False);
            Assert.That(panel.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(report.GetComponentInParent<SafeAreaContainer>(true), Is.Not.Null);
            Assert.That(report.GetComponentInParent<GraphicRaycaster>(true), Is.Not.Null);
            foreach (var field in new[] { "dayText", "soldText", "revenueText" })
            {
                var label = (Text)view.FindProperty(field).objectReferenceValue;
                Assert.That(label.transform.IsChildOf(panel.transform), Is.True);
                Assert.That(label.raycastTarget, Is.False);
                Assert.That(AssetDatabase.GetAssetPath(label.font), Is.EqualTo("Assets/UI/Phase5/Fonts/NotoSansSC-Regular.otf"));
            }
            foreach (var field in new[] { "openButton", "previousButton", "nextButton", "closeButton" })
            {
                var button = (Button)view.FindProperty(field).objectReferenceValue;
                Assert.That(button.transform.IsChildOf(panel.transform), Is.EqualTo(field != "openButton"));
                Assert.That(button.targetGraphic.raycastTarget, Is.True);
            }
        }

        [Test]
        public void ReinstallAfterLegacyBuilderRestoresOnlyEconomyButtons()
        {
            // P14's real installer writes Main. Park and restore the exact original scene bytes.
            // 测试旧 installer 的正式路径，退出时恢复原 Scene，保留 .meta 和 GUID。
            var before = File.ReadAllBytes(Main);
            try
            {
                var scene = EditorSceneManager.OpenScene(Main, OpenSceneMode.Single);
                var report = All<DailyReportView>(scene).Single();
                var buttons = report.GetComponentsInChildren<Button>(true);
                var legacy = report.GetComponentInParent<Canvas>().GetComponentsInChildren<Button>(true)
                    .Except(buttons).ToArray();
                Assert.That(buttons.Length, Is.EqualTo(4));
                Assert.That(legacy, Is.Not.Empty);
                AnimalCafe.EditorTools.Phase14.Phase14CafeLoopSceneSetup.BuildMainCafe();
                Assert.That(buttons.All(b => !b.gameObject.activeSelf), Is.True, "The old installer really hid the P16 buttons");
                Assert.That(EditorApplication.ExecuteMenuItem(Menu + "Install Economy in MainCafe"), Is.True);
                Assert.That(buttons.All(b => b.gameObject.activeSelf), Is.True, "P16 must restore its entry and three report controls");
                Assert.That(legacy.All(b => !b.gameObject.activeSelf), Is.True, "Keep the old development-only actions hidden");
                var panel = (GameObject)new SerializedObject(report).FindProperty("panel").objectReferenceValue;
                Assert.That(panel.activeSelf, Is.False, "The report still opens only on request");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                File.WriteAllBytes(Main, before);
                AssetDatabase.ImportAsset(Main, ImportAssetOptions.ForceUpdate);
            }
        }

        [Test]
        public void ValidationBuildProtectsMainOldScenesAndPrefabs()
        {
            var paths = new[] { Main, "Assets/Scenes/Validation/Phase15BusinessDay.unity",
                "Assets/Scenes/Validation/Phase14CafeLoop.unity", "Assets/Art/Phase14/Customers/PF_Shiba_P14Customer.prefab",
                "Assets/UI/Phase5/Theme/AnimalCafeUiTheme.asset" };
            var before = paths.Select(File.ReadAllBytes).ToArray();
            Assert.That(EditorApplication.ExecuteMenuItem(Menu + "Create Economy Validation Scene"), Is.True);
            Assert.That(File.Exists(Validation), Is.True);
            for (var i = 0; i < paths.Length; i++) Assert.That(File.ReadAllBytes(paths[i]), Is.EqualTo(before[i]), paths[i]);
            var previous = EditorSceneManager.OpenScene(paths[1], OpenSceneMode.Single);
            Assert.That(new SerializedObject(All<CafeLoopController>(previous).Single()).FindProperty("enableEconomy").boolValue, Is.False);
            Assert.That(All<DailyReportView>(previous), Is.Empty);
        }

        static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
    }
}
