using InkBlade.Combat;
using InkBlade.Enemy;
using UnityEngine;

namespace InkBlade.UI
{
    public sealed class InkCombatHud : MonoBehaviour
    {
        [SerializeField] private SamuraiCombatController combatController;
        [SerializeField] private RoninEnemy roninEnemy;

        private Texture2D _inkDarkTex;
        private Texture2D _xuanPaperTex;
        private Texture2D _vermilionTex;
        private Texture2D _internalGreyTex;
        private Texture2D _goldTex;
        private Texture2D _postureBgTex;
        private Font _inkFont;
        private GUIStyle _titleStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _warnStyle;
        private GUIStyle _hintStyle;
        private bool _stylesReady;

        public void Configure(SamuraiCombatController combatCtrl, RoninEnemy ronin)
        {
            combatController = combatCtrl;
            roninEnemy = ronin;
        }

        private void Awake()
        {
            if (combatController == null) combatController = FindObjectOfType<SamuraiCombatController>();
            if (roninEnemy == null) roninEnemy = FindObjectOfType<RoninEnemy>();

            _inkDarkTex = MakeTex(new Color(0.11f, 0.12f, 0.14f, 0.88f));
            _xuanPaperTex = MakeTex(new Color(0.93f, 0.91f, 0.86f, 0.92f));
            _vermilionTex = MakeTex(new Color(0.722f, 0.231f, 0.180f, 0.95f));
            _internalGreyTex = MakeTex(new Color(0.76f, 0.74f, 0.70f, 0.92f));
            _goldTex = MakeTex(new Color(0.95f, 0.79f, 0.42f, 0.95f));
            _postureBgTex = MakeTex(new Color(0.22f, 0.21f, 0.19f, 0.80f));

            if (!Application.isBatchMode)
            {
                try
                {
                    _inkFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "KaiTi", "STKaiti", "FangSong", "Microsoft YaHei", "SimHei" },
                        24);
                }
                catch
                {
                    _inkFont = null;
                }
            }
        }

        private void OnDestroy()
        {
            DestroyTex(_inkDarkTex);
            DestroyTex(_xuanPaperTex);
            DestroyTex(_vermilionTex);
            DestroyTex(_internalGreyTex);
            DestroyTex(_goldTex);
            DestroyTex(_postureBgTex);
            if (_inkFont != null) Destroy(_inkFont);
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }

            _stylesReady = true;
            var font = _inkFont != null ? _inkFont : GUI.skin.font;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.93f, 0.91f, 0.86f, 1f) }
            };

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.93f, 0.91f, 0.86f, 0.92f) }
            };

            _warnStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 68,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.80f, 0.20f, 0.16f, 1f) }
            };

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 13,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = new Color(0.18f, 0.19f, 0.21f, 0.85f) }
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            var w = Screen.width;
            var h = Screen.height;
            var scale = Mathf.Clamp(h / 1080f, 0.85f, 1.5f);

            if (combatController != null && combatController.IssenFlashRemaining > 0f)
            {
                DrawIssenFlashFrame(w, h, combatController.IssenFlashRemaining / 0.20f);
            }

            if (roninEnemy != null && !roninEnemy.IsDead)
            {
                DrawRoninBar(w, scale);
                DrawCenterPrompts(w, h, scale);
            }

            if (combatController != null)
            {
                DrawPlayerBar(h, scale);
            }

            DrawHotkeyLegend(w, h, scale);
        }

        private void DrawRoninBar(float screenW, float scale)
        {
            var barW = 540f * scale;
            var x = (screenW - barW) * 0.5f;
            var y = 32f * scale;
            var vitals = roninEnemy.Vitals;

            GUI.DrawTexture(new Rect(x - 10f, y - 6f, barW + 20f, 64f * scale), _inkDarkTex);
            var labelSuffix = roninEnemy.IsAiPaused ? "（AI 已暂停）" : "";
            GUI.Label(new Rect(x, y - 4f, barW, 24f * scale), $"竹林浪人{labelSuffix}", _titleStyle);

            // Double-layer HP bar: deep vermilion solid HP + grey-white Nine Sols internal injury overlay.
            var hpRect = new Rect(x, y + 24f * scale, barW, 14f * scale);
            GUI.DrawTexture(hpRect, _postureBgTex);
            var hpFillW = barW * Mathf.Clamp01(vitals.HpRatio);
            var injuryW = barW * Mathf.Clamp01(vitals.InternalInjuryRatio);
            GUI.DrawTexture(new Rect(hpRect.x, hpRect.y, hpFillW, hpRect.height), _vermilionTex);
            if (injuryW > 0.5f)
            {
                var injuryX = hpRect.x + Mathf.Max(0f, hpFillW - injuryW);
                GUI.DrawTexture(new Rect(injuryX, hpRect.y, injuryW, hpRect.height), _internalGreyTex);
            }

            // Posture bar below HP.
            var posRect = new Rect(x + barW * 0.1f, y + 43f * scale, barW * 0.8f, 7f * scale);
            GUI.DrawTexture(posRect, _postureBgTex);
            var posFillW = posRect.width * Mathf.Clamp01(vitals.PostureRatio);
            var posTex = vitals.IsPostureBroken
                ? (Mathf.Sin(Time.unscaledTime * 20f) > 0f ? _vermilionTex : _goldTex)
                : _goldTex;
            GUI.DrawTexture(new Rect(posRect.x + (posRect.width - posFillW) * 0.5f, posRect.y, posFillW, posRect.height), posTex);

            if (vitals.HasActiveTalisman)
            {
                var tRatio = Mathf.Clamp01((float)vitals.TalismanFramesRemaining / CombatVitalStats.DefaultTalismanDelayFrames);
                var tRect = new Rect(x + barW * 0.25f, y + 60f * scale, barW * 0.5f, 18f * scale);
                GUI.DrawTexture(tRect, _inkDarkTex);
                GUI.DrawTexture(new Rect(tRect.x, tRect.y + tRect.height - 3f, tRect.width * tRatio, 3f), _vermilionTex);
                GUI.Label(tRect, "符・引爆倒计时", _smallStyle);
            }
        }

        private void DrawCenterPrompts(float screenW, float screenH, float scale)
        {
            var rFsm = roninEnemy.StateMachine;
            if (rFsm.IsPerilousWarningActive)
            {
                var y = screenH * 0.17f;
                GUI.Label(new Rect((screenW - 140f * scale) * 0.5f, y, 140f * scale, 90f * scale), "危", _warnStyle);
                var sub = rFsm.CurrentMove == RoninMoveId.Perilous_Thrust
                    ? "突刺 · Shift/B 看破"
                    : "下扫 · Space/A 踏头";
                GUI.DrawTexture(new Rect((screenW - 220f * scale) * 0.5f, y + 84f * scale, 220f * scale, 26f * scale), _inkDarkTex);
                GUI.Label(new Rect((screenW - 220f * scale) * 0.5f, y + 84f * scale, 220f * scale, 26f * scale), sub, _smallStyle);
            }
            else if (roninEnemy.IsPostureBroken)
            {
                var boxW = 300f * scale;
                var boxRect = new Rect((screenW - boxW) * 0.5f, screenH * 0.22f, boxW, 38f * scale);
                GUI.DrawTexture(boxRect, _inkDarkTex);
                GUI.DrawTexture(new Rect(boxRect.x, boxRect.y + boxRect.height - 3f, boxRect.width, 3f), _vermilionTex);
                GUI.Label(boxRect, "破势 · 左键/RB 一闪处决", _titleStyle);
            }
        }

        private void DrawPlayerBar(float screenH, float scale)
        {
            var barW = 280f * scale;
            var x = 28f * scale;
            var y = screenH - 102f * scale;
            var vitals = combatController.PlayerVitals;

            GUI.DrawTexture(new Rect(x - 10f, y - 8f, barW + 20f, 82f * scale), _inkDarkTex);

            // Player HP.
            var hpRect = new Rect(x, y + 2f, barW, 13f * scale);
            GUI.DrawTexture(hpRect, _postureBgTex);
            GUI.DrawTexture(new Rect(hpRect.x, hpRect.y, barW * Mathf.Clamp01(vitals.HpRatio), hpRect.height), _xuanPaperTex);

            // Player Posture.
            var posRect = new Rect(x, y + 21f * scale, barW, 7f * scale);
            GUI.DrawTexture(posRect, _postureBgTex);
            GUI.DrawTexture(new Rect(posRect.x, posRect.y, barW * Mathf.Clamp01(vitals.PostureRatio), posRect.height), _goldTex);

            // 3 Qi ink orbs.
            for (var i = 0; i < vitals.MaxQi; i++)
            {
                var orbRect = new Rect(x + i * 28f * scale, y + 36f * scale, 20f * scale, 20f * scale);
                GUI.DrawTexture(orbRect, _postureBgTex);
                if (i < vitals.CurrentQi)
                {
                    GUI.DrawTexture(new Rect(orbRect.x + 3f, orbRect.y + 3f, orbRect.width - 6f, orbRect.height - 6f), _goldTex);
                }
            }

            if (combatController.IsInGoldenCounterWindow)
            {
                GUI.Label(new Rect(x + 96f * scale, y + 34f * scale, 180f * scale, 24f * scale), "反击窗・左键/RB", _smallStyle);
            }
        }

        private void DrawIssenFlashFrame(float w, float h, float alpha)
        {
            var prev = GUI.color;
            GUI.color = new Color(0.95f, 0.92f, 0.86f, Mathf.Clamp01(alpha) * 0.55f);
            var t = 28f;
            GUI.DrawTexture(new Rect(0, 0, w, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, h - t, w, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, 0, t, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(w - t, 0, t, h), Texture2D.whiteTexture);
            GUI.color = prev;
        }

        private void DrawHotkeyLegend(float screenW, float screenH, float scale)
        {
            var rect = new Rect(screenW - 560f * scale, screenH - 34f * scale, 540f * scale, 24f * scale);
            GUI.Label(rect, "[R] 重置竹竿 | [T] 重置对决 | [P] 暂停/开启浪人AI | [F1] 调试面板", _hintStyle);
        }

        private static Texture2D MakeTex(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static void DestroyTex(Texture2D tex)
        {
            if (tex != null) Destroy(tex);
        }
    }
}
