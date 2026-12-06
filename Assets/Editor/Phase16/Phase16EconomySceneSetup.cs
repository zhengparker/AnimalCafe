using System;
using System.IO;
using System.Linq;
using AnimalCafe.BusinessDay;
using AnimalCafe.CafeLoop;
using AnimalCafe.Economy;
using AnimalCafe.EditorTools.Phase15;
using AnimalCafe.UI.Components;
using AnimalCafe.UI.Foundation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AnimalCafe.EditorTools.Phase16
{
    public static class Phase16EconomySceneSetup
    {
        public const string ScenePath = "Assets/Scenes/Validation/Phase16Economy.unity";
        public const string Menu = "Tools/AnimalCafe/Phase 16/";

        [MenuItem(Menu + "Create Economy Validation Scene")]
        public static void BuildValidationScene() => Install(ScenePath, true);

        [MenuItem(Menu + "Install Economy in MainCafe")]
        public static void InstallInMainCafe() => Install(Phase15BusinessDaySceneSetup.MainPath, false);

        private static void Install(string path, bool validation)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play before installing the Economy HUD.");
            for (int index = 0; index < SceneManager.sceneCount; index++)
                if (SceneManager.GetSceneAt(index).isDirty)
                    throw new InvalidOperationException("Save open Scenes before installing the Economy HUD.");

            if (validation && !File.Exists(path) && !AssetDatabase.CopyAsset(Phase15BusinessDaySceneSetup.ScenePath, path))
                throw new InvalidOperationException("Could not copy the P15 validation Scene.");
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            var openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var loop = Find<CafeLoopController>(scene);
                var settings = new SerializedObject(loop);
                settings.FindProperty("enableEconomy").boolValue = true;
                settings.FindProperty("initialCoins").longValue = 0;
                settings.FindProperty("coffeePrice").longValue = 10;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var dayView = Find<BusinessDayStatusView>(scene);
                var dayLabel = (Text)new SerializedObject(dayView).FindProperty("status").objectReferenceValue;
                var safe = dayLabel.GetComponentInParent<SafeAreaContainer>(true);
                // 复用既有 HUD 的 Safe Area、缩放及装修显隐 / Share the existing HUD lifecycle.
                var canvas = safe.GetComponentInParent<Canvas>(true);
                Require<GraphicRaycaster>(canvas.gameObject);
                var host = Child(safe.transform, "P16 Economy HUD");
                Stretch(host);
                Require<UiGraphicRegistration>(host.gameObject);
                BuildWidgets(host, loop, validation);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, path))
                    throw new InvalidOperationException("Could not save the Economy HUD: " + path);
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static void BuildWidgets(RectTransform host, CafeLoopController owner, bool validation)
        {
            var theme = AssetDatabase.LoadAssetAtPath<AnimalCafeUiTheme>("Assets/UI/Phase5/Theme/AnimalCafeUiTheme.asset");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Phase5/Sprites/S_UI_RoundedRect.asset");
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Phase5/Fonts/NotoSansSC-Regular.otf");
            if (theme == null || sprite == null || font == null)
                throw new InvalidOperationException("P5 theme, rounded sprite and Noto Sans SC are required.");

            var strip = Child(host, "Balance and report");
            Place(strip, new Vector2(.5f, 0), new Vector2(0, validation ? 216 : 34), new Vector2(248, 48));
            Surface(strip, theme.Colors.Surface, false);
            var balance = Label(strip, "Balance", "余额暂不可用", theme.Colors.Text);
            FillBox(balance.rectTransform, 0, 0, .61f, 1);
            var open = Button(strip, "Open report", "日报");
            FillBox(open.image.rectTransform, .62f, 0, 1, 1);

            var panel = Child(host, "Daily report");
            Place(panel, new Vector2(.5f, validation ? .52f : .5f), Vector2.zero, new Vector2(312, 176));
            Surface(panel, theme.Colors.Surface, true);
            var day = Label(panel, "Day", "日报", theme.Colors.Text);
            FillBox(day.rectTransform, .03f, .72f, .97f, .98f);
            var sold = Label(panel, "Sold", "", theme.Colors.Text);
            FillBox(sold.rectTransform, .03f, .54f, .97f, .74f);
            var revenue = Label(panel, "Revenue", "", theme.Colors.Text);
            FillBox(revenue.rectTransform, .03f, .34f, .97f, .54f);
            var previous = Button(panel, "Previous day", "上一天");
            var next = Button(panel, "Next day", "下一天");
            var close = Button(panel, "Close", "关闭");
            FillBox(previous.image.rectTransform, .025f, .035f, .33f, .31f);
            FillBox(next.image.rectTransform, .3475f, .035f, .6525f, .31f);
            FillBox(close.image.rectTransform, .67f, .035f, .975f, .31f);
            panel.gameObject.SetActive(false);

            var status = Require<EconomyStatusView>(host.gameObject);
            var report = Require<DailyReportView>(host.gameObject);
            Wire(status, ("owner", owner), ("balanceText", balance));
            Wire(report, ("owner", owner), ("openButton", open), ("panel", panel.gameObject),
                ("dayText", day), ("soldText", sold), ("revenueText", revenue), ("previousButton", previous),
                ("nextButton", next), ("closeButton", close));
            status.Bind(owner);
            report.Bind(owner);

            Image Surface(RectTransform rect, Color color, bool hit)
            {
                var image = Require<Image>(rect.gameObject);
                image.color = color;
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
                image.raycastTarget = hit;
                return image;
            }

            Text Label(RectTransform parent, string name, string caption, Color color)
            {
                var rect = Child(parent, name);
                var text = Require<Text>(rect.gameObject);
                text.text = caption;
                text.font = font;
                text.fontSize = Mathf.RoundToInt(theme.Typography.Body.FontSize);
                text.color = color;
                text.alignment = TextAnchor.MiddleCenter;
                text.raycastTarget = false;
                return text;
            }

            Button Button(RectTransform parent, string name, string caption)
            {
                var rect = Child(parent, name);
                // Reinstall only our own controls after a legacy HUD installer hid its descendants.
                rect.gameObject.SetActive(true);
                var background = Surface(rect, theme.Colors.Accent, true);
                var button = Require<UnityEngine.UI.Button>(rect.gameObject);
                button.targetGraphic = background;
                var label = Label(rect, "Label", caption, theme.Colors.Surface);
                Stretch(label.rectTransform);
                return button;
            }
        }

        private static void Wire(Object target, params (string field, Object value)[] fields)
        {
            var data = new SerializedObject(target);
            foreach (var (field, value) in fields) data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private static T Require<T>(GameObject target) where T : Component =>
            target.GetComponent<T>() ?? target.AddComponent<T>();

        private static RectTransform Child(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found != null) return (RectTransform)found;
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect) => FillBox(rect, 0, 0, 1, 1);

        private static void FillBox(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
