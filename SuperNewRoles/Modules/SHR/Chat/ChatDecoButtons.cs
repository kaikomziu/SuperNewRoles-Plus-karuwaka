using System;
using System.Text.RegularExpressions;
using HarmonyLib;
using SuperNewRoles.Modules;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace SuperNewRoles.Mode;

/// <summary>
/// MOD 導入者のチャット欄の上に出す装飾ボタン。
/// 押すと入力中の文章をタグで囲む。SHR の部屋では /c を自動で付けるので、MOD なしの人にも装飾が見える。
/// </summary>
internal static class ChatDecoButtons
{
    private sealed record Deco(string Label, string Open, string Close, Color LabelColor);

    private static readonly Deco[] Decos =
    {
        new("大", "<size=150%>", "</size>", Color.white),
        new("特大", "<size=250%>", "</size>", Color.white),
        new("小", "<size=70%>", "</size>", Color.white),
        new("B", "<b>", "</b>", Color.white),
        new("赤", "<color=#ff4040>", "</color>", new Color(1f, 0.25f, 0.25f)),
        new("青", "<color=#4da6ff>", "</color>", new Color(0.3f, 0.65f, 1f)),
        new("黄", "<color=#ffd700>", "</color>", new Color(1f, 0.85f, 0f)),
        new("緑", "<color=#40ff40>", "</color>", new Color(0.25f, 1f, 0.25f)),
    };

    private static GameObject root;
    private static bool failed;
    private static int HostCharacterLimit => (int)SHRUserFiles.GetFloat("HostCharacterLimit", 500f, 100f, 1000f);
    private const int DefaultCharacterLimit = 100;

    [HarmonyPatch(typeof(ChatController), nameof(ChatController.Update))]
    public static class CreatePatch
    {
        public static void Postfix(ChatController __instance)
        {
            if (__instance?.freeChatField == null) return;
            // ホストだけ文字数制限を広げる。ホストからの長いチャットはサーバーに通る（TOH系も同じ）が、
            // ゲストが100文字を超えて送るとサーバーに不正扱いで切断されるおそれがあるので、ゲストは元のまま
            var area = __instance.freeChatField.textArea;
            int limit = AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost ? HostCharacterLimit : DefaultCharacterLimit;
            if (area.characterLimit != limit) area.characterLimit = limit;
            if (root == null && !failed)
            {
                try { Create(__instance); }
                catch (Exception error)
                {
                    failed = true;
                    if (root != null) UnityEngine.Object.Destroy(root);
                    root = null;
                    Logger.Error($"ChatDecoButtons create failed: {error}");
                }
            }
            if (root != null)
                root.SetActive(__instance.IsOpenOrOpening && __instance.freeChatField.gameObject.activeInHierarchy);
        }
    }

    // バニラは < > などの記号をチャット欄で弾くので、チャット欄だけ制御文字以外を全部通す（EHR などと同じ方法）
    [HarmonyPatch(typeof(TextBoxTMP), nameof(TextBoxTMP.IsCharAllowed))]
    public static class AllowSymbolsPatch
    {
        public static bool Prefix(TextBoxTMP __instance, char i, ref bool __result)
        {
            var chat = HudManager.InstanceExists ? HudManager.Instance.Chat : null;
            if (chat == null || chat.freeChatField == null || __instance != chat.freeChatField.textArea) return true;
            if (!string.IsNullOrEmpty(Input.compositionString)) { __result = true; return false; }
            __result = i is not ('\b' or '\r' or '[');
            return false;
        }
    }

    // 文字数の表示を本当の上限に合わせる（バニラは常に /100 と出る）。EHR と同じ方法
    [HarmonyPatch(typeof(FreeChatInputField), nameof(FreeChatInputField.UpdateCharCount))]
    public static class CharCountPatch
    {
        public static void Postfix(FreeChatInputField __instance)
        {
            if (__instance?.textArea == null || __instance.charCountText == null) return;
            int length = __instance.textArea.text.Length;
            int limit = __instance.textArea.characterLimit;
            __instance.charCountText.SetText($"{length}/{limit}");
            __instance.charCountText.enableWordWrapping = false;
            __instance.charCountText.color = length >= limit ? Color.red : length >= limit * 0.8f ? new Color(0.8f, 0.6f, 0f) : Color.black;
        }
    }

    private static void Create(ChatController chat)
    {
        var field = chat.freeChatField;
        var sourceText = field.textArea.outputText;
        if (sourceText == null) return;
        // < > を入力できるようにする
        field.textArea.AllowSymbols = true;

        root = new GameObject("ChatDecoButtons") { layer = 5 };
        root.transform.SetParent(field.transform, false);
        root.transform.localPosition = new Vector3(-1.9f, 0.62f, -1f);

        for (int i = 0; i < Decos.Length; i++)
        {
            var deco = Decos[i];
            var button = new GameObject("Deco_" + deco.Label) { layer = 5 };
            button.transform.SetParent(root.transform, false);
            button.transform.localPosition = new Vector3(i * 0.55f, 0f, 0f);

            // 背景（文字や当たり判定まで伸びないよう、別の子オブジェクトにする）
            var backgroundObject = new GameObject("Background") { layer = 5 };
            backgroundObject.transform.SetParent(button.transform, false);
            var background = backgroundObject.AddComponent<SpriteRenderer>();
            background.sprite = AssetManager.GetAsset<Sprite>("processed_white2.png");
            background.color = new Color(0.15f, 0.15f, 0.15f, 0.85f);
            var spriteSize = background.sprite != null ? background.sprite.bounds.size : Vector3.one;
            if (spriteSize.x > 0 && spriteSize.y > 0)
                backgroundObject.transform.localScale = new Vector3(0.5f / spriteSize.x, 0.35f / spriteSize.y, 1f);

            // 文字
            var label = UnityEngine.Object.Instantiate(sourceText, button.transform);
            label.name = "Label";
            label.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            label.transform.localScale = Vector3.one;
            label.enableWordWrapping = false;
            label.fontSize = label.fontSizeMin = label.fontSizeMax = 1.6f;
            label.enableAutoSizing = false;
            label.alignment = TextAlignmentOptions.Center;
            label.color = deco.LabelColor;
            label.text = deco.Label;
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(0.5f, 0.35f);
            label.rectTransform.anchoredPosition = Vector2.zero;
            label.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            label.horizontalAlignment = HorizontalAlignmentOptions.Center;
            label.verticalAlignment = VerticalAlignmentOptions.Middle;

            var collider = button.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.5f, 0.35f);
            var passive = button.AddComponent<PassiveButton>();
            passive.Colliders = new Collider2D[] { collider };
            passive.OnClick = new();
            passive.OnClick.AddListener((UnityAction)(() => Apply(chat, deco)));
            passive.OnMouseOver = new();
            passive.OnMouseOver.AddListener((UnityAction)(() => background.color = new Color(0.35f, 0.35f, 0.35f, 0.95f)));
            passive.OnMouseOut = new();
            passive.OnMouseOut.AddListener((UnityAction)(() => background.color = new Color(0.15f, 0.15f, 0.15f, 0.85f)));
        }
    }

    private static void Apply(ChatController chat, Deco deco)
    {
        var area = chat.freeChatField.textArea;
        string text = area.text ?? "";
        // SHR の部屋では /c を付けて、MOD なしの人にもタグが効くようにする
        bool shr = ModeManager.IsMode(ModeId.SuperHostRoles);
        string body = Regex.Replace(text, @"^\s*/(c|deco|装飾)\s+", "");
        string result = deco.Open + body + deco.Close;
        if (shr) result = "/c " + result;
        area.SetText(result, "");
        area.GiveFocus();
    }
}
