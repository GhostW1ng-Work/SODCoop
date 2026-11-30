using System;
using System.Collections.Generic;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

namespace SodCoop
{
    internal static partial class Net
    {
        const byte MsgChat = 47;
        const int ChatMaxLen = 200, ChatKeep = 40, ChatShown = 8, ChatShownOpen = 14;
        const float ChatFadeAfter = 15f;

        sealed class ChatLine { public string who, text; public float at; public bool mine; }
        static readonly List<ChatLine> chatLines = new List<ChatLine>();
        static bool chatOpen;
        static GameObject chatRoot;
        static TMPro.TMP_InputField chatField;
        static string chatKeyName; static KeyCode chatKey = KeyCode.Return;
        static GUIStyle chatStyle, chatShadow;

        internal static bool ChatOpen { get { return chatOpen; } }

        static KeyCode ChatKey()
        {
            string s = Plugin.CfgChatKey.Value ?? "Return";
            if (s != chatKeyName) { chatKeyName = s; KeyCode k; chatKey = Enum.TryParse<KeyCode>(s.Trim(), true, out k) ? k : KeyCode.Return; }
            return chatKey;
        }

        internal static void ChatTick()
        {
            bool live = manager != null && RtMode != NetMode.Off && !xferMode && !InMainMenu() && Player.Instance != null;
            if (!live) { if (chatOpen) ChatClose(); return; }
            if (!chatOpen)
            {
                if (cheatOpen || NetMenu.Open || CharEditor.Open) return;
                try { if (KeyDown(ChatKey())) ChatOpenNow(); } catch (Exception __e) { Err.Swallow(__e); }
                return;
            }
            if (chatField == null) { ChatClose(); return; }
            bool send = false, cancel = false;
            try { send = KeyDown(KeyCode.Return) || KeyDown(KeyCode.KeypadEnter); cancel = KeyDown(KeyCode.Escape); } catch (Exception __e) { Err.Swallow(__e); }
            if (cancel) { ChatClose(); return; }
            if (send)
            {
                string t = (chatField.text ?? "").Trim();
                if (t.Length > ChatMaxLen) t = t.Substring(0, ChatMaxLen);
                if (t != "") ChatSend(t);
                ChatClose();
                return;
            }
            if (!chatField.isFocused) { try { chatField.ActivateInputField(); } catch (Exception __e) { Err.Swallow(__e); } }
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        static void ChatOpenNow()
        {
            if (!UiKit.Init()) return;
            if (chatRoot == null)
            {
                chatRoot = new GameObject("SodCoop Chat");
                var rt = chatRoot.AddComponent<RectTransform>();
                rt.SetParent(UiKit.OverlayRoot(), false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero; rt.pivot = Vector2.zero;
                rt.anchoredPosition = new Vector2(20f, 40f); rt.sizeDelta = new Vector2(900f, 46f);
                chatField = UiKit.Input(chatRoot.transform, 0f, 0f, 900f, 46f, "", ChatMaxLen, false);
            }
            chatRoot.SetActive(true);
            chatField.text = "";
            chatOpen = true;
            CheatInput(false);
            try { chatField.Select(); chatField.ActivateInputField(); } catch (Exception __e) { Err.Swallow(__e); }
        }

        static void ChatClose()
        {
            chatOpen = false;
            try { if (chatField != null) chatField.DeactivateInputField(); } catch (Exception __e) { Err.Swallow(__e); }
            if (chatRoot != null) chatRoot.SetActive(false);
            if (Player.Instance != null) CheatInput(true);
        }

        static void ChatSend(string text)
        {
            if (manager == null) return;
            var w = new NetDataWriter(); w.Put(MsgChat); w.Put(text);
            manager.SendToAll(w, DeliveryMethod.ReliableOrdered);
            ChatAdd(UiKit.T("You", "Вы"), text, true);
        }

        static void OnChatMsg(RP rp, NetDataReader r, int senderPid)
        {
            string text = r.AvailableBytes > 0 ? r.GetString() : "";
            if (text.Length > ChatMaxLen) text = text.Substring(0, ChatMaxLen);
            if (text.Trim() == "") return;
            ChatAdd(PlayerLabel(rp != null ? rp.pid : senderPid), text, false);
        }

        static void ChatAdd(string who, string text, bool mine)
        {
            chatLines.Add(new ChatLine { who = who, text = text, at = Time.realtimeSinceStartup, mine = mine });
            while (chatLines.Count > ChatKeep) chatLines.RemoveAt(0);
            Plugin.L.LogInfo($"[CHAT] {who}: {text}");
        }

        static void DrawChatHud()
        {
            if (chatLines.Count == 0 && !chatOpen) return;
            if (chatStyle == null)
            {
                chatStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.LowerLeft, wordWrap = false };
                chatShadow = new GUIStyle(chatStyle);
            }
            float now = Time.realtimeSinceStartup;
            int shown = chatOpen ? ChatShownOpen : ChatShown;
            float bottom = 1080f - (chatOpen ? 100f : 60f);
            int drawn = 0;
            for (int i = chatLines.Count - 1; i >= 0 && drawn < shown; i--)
            {
                var l = chatLines[i];
                float age = now - l.at;
                float a = chatOpen ? 1f : Mathf.Clamp01((ChatFadeAfter + 2f - age) / 2f);
                if (a <= 0f) break;
                string s = l.who + ": " + l.text;
                float y = bottom - 26f * (drawn + 1);
                chatShadow.normal.textColor = new Color(0f, 0f, 0f, 0.9f * a);
                chatStyle.normal.textColor = l.mine ? new Color(0.75f, 0.95f, 1f, a) : new Color(1f, 0.96f, 0.85f, a);
                GUI.Label(new Rect(22f, y + 1f, 1600f, 26f), s, chatShadow);
                GUI.Label(new Rect(21f, y, 1600f, 26f), s, chatStyle);
                drawn++;
            }
        }
    }
}
