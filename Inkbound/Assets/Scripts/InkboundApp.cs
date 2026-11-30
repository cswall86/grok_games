using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace Inkbound
{
    public class InkboundApp : MonoBehaviour
    {
        const string MissingProxy =
            "The proxy URL is empty. In the Project window, select Assets/Settings/InkboundConfig and paste the URL of your Inkbound server function. The Anthropic key stays on that server, not in this game.";

        public InkboundConfig config;

        enum Panel { Landing, Session, Playing }

        readonly StorySession story = new StorySession();
        readonly List<LoreEntry> codex = new List<LoreEntry>();

        Panel panel = Panel.Landing;
        string pickedGenre;
        bool loading;
        string errorText = "";
        int revealed;
        bool textDone;
        bool skipReveal;
        int requestSerial;
        float lorePingUntil;
        string codexPath;
        Font font;
        Sprite pixel;
        Coroutine revealRoutine;

        Image background;
        Image vignette;
        GameObject playingRoot;
        GameObject landingRoot;
        GameObject sessionRoot;
        GameObject codexRoot;
        RectTransform warp;
        Text proseText;
        Text loadingLabel;
        Text playError;
        Text wildcardLabel;
        InputField wildcardField;
        RectTransform choiceRoot;
        RectTransform inventoryRoot;
        GameObject endRoot;
        Text endTitle;
        Text endStats;
        Image sanityFill;
        GameObject sanityRoot;
        GameObject hpRoot;
        Image hpFill;
        GameObject soulRoot;
        Image soulFill;
        Image progressFill;
        Text codexIcon;
        ScrollRect scroll;
        Text landingCodexLabel;
        Button landingCodexButton;
        Text sessionGenre;
        Text sessionLoading;
        Text sessionError;
        RectTransform codexList;
        Text codexHeading;

        void Awake()
        {
            codexPath = Path.Combine(Application.persistentDataPath, "inkbound-codex.json");
            codex.AddRange(CodexStore.Load(codexPath));
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            pixel = MakePixel();
            EnsureEventSystem();
            BuildUi();
            Show(Panel.Landing);
        }

        void Update()
        {
            AnimateHorror();
            PollWildcardEnter();
            if (codexIcon != null && Time.unscaledTime > lorePingUntil && codexIcon.color != Dim())
                codexIcon.color = Dim();
        }

        void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        void Show(Panel next)
        {
            panel = next;
            Refresh();
        }

        void PickGenre(string genre)
        {
            pickedGenre = genre;
            Show(Panel.Session);
        }

        void BackToLanding()
        {
            if (loading) return;
            pickedGenre = null;
            errorText = "";
            Show(Panel.Landing);
        }

        void BeginSession(string sessionId)
        {
            if (loading || string.IsNullOrEmpty(pickedGenre)) return;
            story.Prepare(pickedGenre, sessionId);
            StartCoroutine(PostBeat(story.SystemPrompt(), story.OpeningUserMessage(), AcceptOpening));
        }

        void AcceptOpening(Beat beat)
        {
            story.ApplyOpening(beat);
            KeepLore();
            panel = Panel.Playing;
            BeginReveal(false);
        }

        void Pick(string choice)
        {
            if (loading || !textDone || story.Ended) return;
            string system = story.SystemPrompt();
            string user = story.ChoiceUserMessage(choice);
            StartCoroutine(PostBeat(system, user, beat =>
            {
                story.ApplyChoice(choice, beat);
                KeepLore();
                BeginReveal(false);
            }));
        }

        void Restore()
        {
            if (loading) return;
            if (!story.Restore()) return;
            errorText = "";
            BeginReveal(true);
        }

        void PlayAgain()
        {
            requestSerial++;
            loading = false;
            errorText = "";
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            Show(Panel.Session);
        }

        void MainMenu()
        {
            requestSerial++;
            loading = false;
            errorText = "";
            pickedGenre = null;
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            Show(Panel.Landing);
        }

        void KeepLore()
        {
            if (string.IsNullOrEmpty(story.PendingLore)) return;
            codex.Add(new LoreEntry
            {
                Text = story.PendingLore,
                Date = DateTime.Now.ToString("MMM d, yyyy", CultureInfo.GetCultureInfo("en-US"))
            });
            CodexStore.Save(codexPath, codex);
            lorePingUntil = Time.unscaledTime + 3.5f;
            story.PendingLore = null;
        }

        void BeginReveal(bool skip)
        {
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            skipReveal = skip;
            revealRoutine = StartCoroutine(Reveal());
        }

        IEnumerator Reveal()
        {
            if (skipReveal || story.Sentences.Count == 0)
            {
                skipReveal = false;
                revealed = story.Sentences.Count;
                textDone = true;
                ShowProse();
                Refresh();
                yield break;
            }
            revealed = 0;
            textDone = false;
            ShowProse();
            Refresh();
            yield return new WaitForSeconds(0.38f);
            for (int i = 1; i <= story.Sentences.Count; i++)
            {
                revealed = i;
                ShowProse();
                if (i < story.Sentences.Count) yield return new WaitForSeconds(0.68f);
            }
            yield return new WaitForSeconds(0.25f);
            textDone = true;
            Refresh();
        }

        IEnumerator PostBeat(string system, string user, Action<Beat> onOk)
        {
            int serial = ++requestSerial;
            loading = true;
            errorText = "";
            Refresh();

            string url = config != null && config.proxyUrl != null ? config.proxyUrl.Trim() : "";
            if (url.Length < 8 || url.IndexOf("http", StringComparison.Ordinal) != 0)
            {
                loading = false;
                errorText = MissingProxy;
                Refresh();
                yield break;
            }

            var payload = new StringBuilder();
            payload.Append("{\"system\":");
            payload.Append(JsonLite.Quote(system));
            payload.Append(",\"messages\":[{\"role\":\"user\",\"content\":");
            payload.Append(JsonLite.Quote(user));
            payload.Append("}]}");

            using (var req = new UnityWebRequest(url, "POST"))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(payload.ToString());
                req.uploadHandler = new UploadHandlerRaw(bytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
#if !UNITY_WEBGL || UNITY_EDITOR
                req.timeout = 90;
#endif
                yield return req.SendWebRequest();
                if (serial != requestSerial) yield break;
                loading = false;
                if (req.result != UnityWebRequest.Result.Success)
                {
                    string body = req.downloadHandler != null ? req.downloadHandler.text : "";
                    errorText = Gentle(FailureDetail(body, req.responseCode));
                    Refresh();
                    yield break;
                }
                Beat beat;
                string parseError;
                if (!ResponseParser.TryParseModelResponse(req.downloadHandler.text, out beat, out parseError))
                {
                    errorText = Gentle(parseError);
                    Refresh();
                    yield break;
                }
                onOk(beat);
            }
        }

        static string FailureDetail(string body, long code)
        {
            Beat ignored;
            string message;
            if (!string.IsNullOrEmpty(body) && !ResponseParser.TryParseModelResponse(body, out ignored, out message) && !string.IsNullOrEmpty(message))
                return message;
            if (code > 0) return "HTTP " + code;
            return "The request failed.";
        }

        static string Gentle(string detail)
        {
            const string lead = "The ink smudged. The story is still here — try that again.";
            if (string.IsNullOrEmpty(detail)) return lead;
            detail = detail.Replace("\n", " ").Replace("\r", " ").Trim();
            if (detail.Length > 180) detail = detail.Substring(0, 180) + "…";
            return lead + "\n" + detail;
        }

        void Refresh()
        {
            Theme theme = ThemeFor();
            if (background != null) background.color = theme.Background;
            bool playing = panel == Panel.Playing;
            if (playingRoot != null) playingRoot.SetActive(playing);
            if (landingRoot != null) landingRoot.SetActive(panel == Panel.Landing);
            if (sessionRoot != null) sessionRoot.SetActive(panel == Panel.Session);
            if (panel == Panel.Landing) RefreshLanding();
            if (panel == Panel.Session) RefreshSession(theme);
            if (playing) RefreshPlaying(theme);
        }

        void RefreshLanding()
        {
            bool any = codex.Count > 0;
            if (landingCodexButton != null) landingCodexButton.gameObject.SetActive(any);
            if (landingCodexLabel != null)
            {
                string noun = codex.Count == 1 ? "fragment" : "fragments";
                landingCodexLabel.text = "◆  CODEX  ·  " + codex.Count + " " + noun;
            }
        }

        void RefreshSession(Theme theme)
        {
            if (sessionGenre != null)
            {
                sessionGenre.text = string.IsNullOrEmpty(pickedGenre) ? "" : pickedGenre.ToUpperInvariant();
                sessionGenre.color = theme.Accent;
            }
            if (sessionLoading != null) sessionLoading.gameObject.SetActive(loading);
            if (sessionError != null)
            {
                sessionError.text = errorText;
                sessionError.gameObject.SetActive(!string.IsNullOrEmpty(errorText));
            }
        }

        void RefreshPlaying(Theme theme)
        {
            if (codexIcon != null)
                codexIcon.color = Time.unscaledTime < lorePingUntil ? theme.Accent : Dim();
            SessionInfo info;
            int max = Sessions.TryGet(story.SessionId, out info) ? info.Beats : 25;
            float prog = max <= 0 ? 0f : Mathf.Clamp01(story.Beat / (float)max);
            if (progressFill != null)
            {
                progressFill.color = theme.Accent;
                SetBar(progressFill.rectTransform, prog);
            }
            bool horror = story.Genre == "horror";
            if (sanityRoot != null) sanityRoot.SetActive(horror);
            if (hpRoot != null) hpRoot.SetActive(!horror);
            if (soulRoot != null) soulRoot.SetActive(!horror);
            if (horror && sanityFill != null)
            {
                SetBar(sanityFill.rectTransform, story.Sanity / 100f);
                sanityFill.color = FromHsl(story.Sanity * 0.35f, 0.65f, 0.38f);
            }
            if (!horror && hpFill != null)
            {
                SetBar(hpFill.rectTransform, story.Health / 100f);
                hpFill.color = Hex("3a8040");
            }
            if (!horror && soulFill != null) LayoutSoul();
            if (proseText != null) proseText.color = theme.Text;
            if (loadingLabel != null)
                loadingLabel.gameObject.SetActive(loading && (story.Sentences.Count == 0 || textDone) && !story.Ended);
            bool showChoices = textDone && !loading && !story.Ended;
            if (wildcardLabel != null)
            {
                bool showWild = showChoices && !string.IsNullOrEmpty(story.Wildcard);
                wildcardLabel.gameObject.SetActive(showWild);
                wildcardLabel.text = story.Wildcard ?? "";
                if (wildcardField != null)
                {
                    wildcardField.gameObject.SetActive(showWild);
                    string typed = story.WildcardText ?? "";
                    if (wildcardField.text != typed) wildcardField.text = typed;
                }
            }
            if (choiceRoot != null) choiceRoot.gameObject.SetActive(showChoices);
            if (showChoices) RebuildChoices(theme);
            RebuildInventory(theme, textDone && !horror);
            if (endRoot != null) endRoot.SetActive(textDone && story.Ended);
            if (textDone && story.Ended) FillEnding(theme, info);
            if (playError != null)
            {
                playError.text = errorText;
                playError.gameObject.SetActive(showChoices && !string.IsNullOrEmpty(errorText));
            }
        }

        void FillEnding(Theme theme, SessionInfo info)
        {
            if (endTitle != null)
            {
                endTitle.text = story.ReputationTitle ?? "";
                endTitle.color = theme.Accent;
            }
            if (endStats == null) return;
            string meters = story.Genre == "horror"
                ? "Sanity remaining: " + story.Sanity + "%"
                : "Soul: " + (story.Duality > 0 ? "+" : "") + story.Duality + "  ·  Health: " + story.Health + "%";
            string length = info != null ? info.Label : "";
            endStats.text = meters + "  ·  " + length;
        }

        void LayoutSoul()
        {
            float pct = Mathf.Abs(story.Duality) / 50f * 50f;
            float left = story.Duality >= 0 ? 50f : 50f - pct;
            var rt = soulFill.rectTransform;
            rt.anchorMin = new Vector2(left / 100f, 0f);
            rt.anchorMax = new Vector2((left + pct) / 100f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            soulFill.color = story.Duality > 0 ? Hex("c49018") : Hex("7a1818");
        }

        void RebuildChoices(Theme theme)
        {
            Clear(choiceRoot);
            int stage = story.Genre == "horror" ? Reputation.HorrorStage(story.Sanity) : 0;
            for (int i = 0; i < story.Choices.Count; i++)
            {
                string choice = story.Choices[i];
                Text label;
                Button button = MakeButton(choiceRoot, "", 20, TextAnchor.MiddleLeft, 52, out label);
                label.text = ((char)('A' + i)) + ".   " + choice;
                label.color = theme.Text;
                Tint(button, theme.Border, theme.Text);
                if (stage >= 3)
                    button.GetComponent<RectTransform>().localEulerAngles = new Vector3(0f, 0f, (i % 2 == 1 ? 1f : -1f) * stage * 0.35f);
                button.onClick.AddListener(() => Pick(choice));
            }
            if (story.Checkpoints.Count > 0)
            {
                Text restoreLabel;
                Button restore = MakeButton(choiceRoot, "↩  Return to last crossroads", 14, TextAnchor.MiddleLeft, 36, out restoreLabel);
                restoreLabel.color = Dim();
                Tint(restore, new Color(0f, 0f, 0f, 0f), Dim());
                restore.onClick.AddListener(Restore);
            }
        }

        void RebuildInventory(Theme theme, bool show)
        {
            if (inventoryRoot == null) return;
            Clear(inventoryRoot);
            inventoryRoot.gameObject.SetActive(show && story.Inventory.Count > 0);
            if (!show) return;
            for (int i = 0; i < story.Inventory.Count; i++)
            {
                Text chip = MakeText(inventoryRoot, "◈  " + story.Inventory[i], 14, TextAnchor.MiddleLeft, theme.Accent);
                var layout = chip.gameObject.AddComponent<LayoutElement>();
                layout.minHeight = 22;
                layout.preferredWidth = 160;
            }
        }

        void ShowProse()
        {
            if (proseText == null) return;
            int count = revealed;
            if (count > story.Sentences.Count) count = story.Sentences.Count;
            if (count < 0) count = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(story.Sentences[i]);
            }
            proseText.text = sb.ToString();
            if (scroll != null)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = 0f;
            }
        }

        void AnimateHorror()
        {
            if (warp == null) return;
            if (panel != Panel.Playing || story.Genre != "horror")
            {
                warp.localEulerAngles = Vector3.zero;
                if (vignette != null) vignette.gameObject.SetActive(false);
                return;
            }
            int stage = Reputation.HorrorStage(story.Sanity);
            float amp = stage == 0 ? 0f : stage == 1 ? 0.15f : stage == 2 ? 0.45f : stage == 3 ? 0.9f : 1.7f;
            float speed = stage <= 1 ? 0.8f : stage == 2 ? 1.4f : stage == 3 ? 2.2f : 3.4f;
            warp.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(Time.unscaledTime * speed) * amp);
            if (vignette == null) return;
            vignette.gameObject.SetActive(stage >= 2);
            if (stage < 2) return;
            float alpha = 0.12f + (stage - 2) * 0.1f;
            if (stage >= 3) alpha *= 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.1f));
            Color color = vignette.color;
            color.a = alpha;
            vignette.color = color;
            if (sanityFill != null && stage >= 3)
            {
                Color bar = sanityFill.color;
                bar.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
                sanityFill.color = bar;
            }
        }

        void PollWildcardEnter()
        {
            if (panel != Panel.Playing || !textDone || loading || story.Ended) return;
            if (wildcardField == null || !wildcardField.gameObject.activeInHierarchy || !wildcardField.isFocused) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || keyboard.enterKey == null || !keyboard.enterKey.wasPressedThisFrame) return;
            if (story.Choices.Count == 0) return;
            story.WildcardText = wildcardField.text;
            Pick(story.Choices[0]);
        }

        void OnWildcardChanged(string value)
        {
            story.WildcardText = value ?? "";
        }

        Theme ThemeFor()
        {
            string genre = panel == Panel.Playing ? story.Genre : pickedGenre;
            if (genre == "horror") return HorrorTheme(panel == Panel.Playing ? story.Sanity : 100);
            if (genre == "fantasy") return FantasyTheme(panel == Panel.Playing ? story.Duality : 0);
            return new Theme(Hex("080808"), Hex("e0ddd8"), Hex("555555"), Hex("181818"));
        }

        static Theme HorrorTheme(int sanity)
        {
            int stage = Reputation.HorrorStage(sanity);
            float d = (100 - sanity) / 100f;
            Color bg = new Color((8f + d * 12f) / 255f, (6f + d * 2f) / 255f, (6f + d * 2f) / 255f, 1f);
            string[] text = { "e0ddd8", "d2cbc3", "c0b4a8", "a89278", "987060" };
            string[] border = { "181818", "221010", "2c1010", "361414", "401616" };
            return new Theme(bg, Hex(text[stage]), Hex("8b0000"), Hex(border[stage]));
        }

        static Theme FantasyTheme(int duality)
        {
            if (duality > 20) return new Theme(Hex("0e0b03"), Hex("f5e6bc"), Hex("d4a847"), Hex("2e2608"));
            if (duality < -20) return new Theme(Hex("0b0205"), Hex("c9a0a0"), Hex("8b1a1a"), Hex("240808"));
            return new Theme(Hex("090916"), Hex("d0ccee"), Hex("7b68ee"), Hex("1a1a30"));
        }

        struct Theme
        {
            public Color Background;
            public Color Text;
            public Color Accent;
            public Color Border;
            public Theme(Color background, Color text, Color accent, Color border)
            {
                Background = background;
                Text = text;
                Accent = accent;
                Border = border;
            }
        }

        void BuildUi()
        {
            var canvasGo = new GameObject("InkboundCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            Transform root = canvasGo.transform;

            background = MakeImage(root, "Background", Hex("080808"));
            Stretch(background.rectTransform, 0f, 0f, 0f, 0f);
            background.raycastTarget = false;

            vignette = MakeImage(root, "Vignette", new Color(0.24f, 0f, 0f, 0.2f));
            vignette.sprite = MakeVignette();
            Stretch(vignette.rectTransform, 0f, 0f, 0f, 0f);
            vignette.raycastTarget = false;
            vignette.gameObject.SetActive(false);

            playingRoot = New("Playing", root);
            Stretch(Rt(playingRoot), 0f, 0f, 0f, 0f);
            BuildPlaying(playingRoot.transform);

            landingRoot = New("Landing", root);
            Stretch(Rt(landingRoot), 0f, 0f, 0f, 0f);
            BuildLanding(landingRoot.transform);

            sessionRoot = New("Session", root);
            Stretch(Rt(sessionRoot), 0f, 0f, 0f, 0f);
            BuildSession(sessionRoot.transform);

            codexRoot = New("Codex", root);
            Stretch(Rt(codexRoot), 0f, 0f, 0f, 0f);
            BuildCodex(codexRoot.transform);
            codexRoot.SetActive(false);
        }

        void BuildPlaying(Transform root)
        {
            var header = MakeImage(root, "Header", new Color(0f, 0f, 0f, 0.35f));
            Anchor(header.rectTransform, 0f, 1f, 1f, 1f, 0f, -56f, 0f, 0f);
            var title = MakeText(header.transform, "INKBOUND", 12, TextAnchor.MiddleLeft, Dim());
            Anchor(title.rectTransform, 0f, 0f, 0.4f, 1f, 18f, 8f, 0f, -8f);

            var meters = New("Meters", header.transform);
            var meterRt = Rt(meters);
            Anchor(meterRt, 1f, 0f, 1f, 1f, -280f, 10f, -8f, -10f);
            var row = meters.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 16f;
            row.childAlignment = TextAnchor.MiddleRight;
            row.childControlWidth = false;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;

            sanityRoot = Meter(meters.transform, "SANITY", out _, out sanityFill);
            hpRoot = Meter(meters.transform, "HP", out _, out hpFill);
            soulRoot = Meter(meters.transform, "SOUL", out _, out soulFill);
            codexIcon = MakeText(meters.transform, "◆", 18, TextAnchor.MiddleCenter, Dim());
            var iconLayout = codexIcon.gameObject.AddComponent<LayoutElement>();
            iconLayout.minWidth = 28;
            iconLayout.preferredWidth = 28;
            var iconButton = codexIcon.gameObject.AddComponent<Button>();
            iconButton.targetGraphic = MakeImage(codexIcon.transform, "Hit", new Color(1f, 1f, 1f, 0f));
            Stretch(iconButton.targetGraphic.rectTransform, 0f, 0f, 0f, 0f);
            iconButton.onClick.AddListener(OpenCodex);

            var progress = MakeImage(root, "ProgressTrack", Hex("0e0e0e"));
            Anchor(progress.rectTransform, 0f, 1f, 1f, 1f, 0f, -58f, 0f, -56f);
            progressFill = MakeImage(progress.transform, "ProgressFill", Hex("8b0000"));
            Stretch(progressFill.rectTransform, 0f, 0f, 0f, 0f);
            progressFill.raycastTarget = false;

            var viewport = MakeImage(root, "Viewport", new Color(0f, 0f, 0f, 0f));
            Anchor(viewport.rectTransform, 0f, 0f, 1f, 1f, 0f, 0f, 0f, -58f);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;
            scroll.viewport = viewport.rectTransform;

            var content = New("Content", viewport.transform);
            warp = Rt(content);
            warp.anchorMin = new Vector2(0f, 1f);
            warp.anchorMax = new Vector2(1f, 1f);
            warp.pivot = new Vector2(0.5f, 1f);
            warp.offsetMin = Vector2.zero;
            warp.offsetMax = Vector2.zero;
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 36, 48);
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fit = content.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = warp;

            proseText = MakeText(content.transform, "", 22, TextAnchor.UpperLeft, Hex("e0ddd8"));
            proseText.lineSpacing = 1.15f;
            var proseLayout = proseText.gameObject.AddComponent<LayoutElement>();
            proseLayout.minHeight = 80;
            proseLayout.flexibleWidth = 1;

            inventoryRoot = Rt(New("Inventory", content.transform));
            var inv = inventoryRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            inv.spacing = 8f;
            inv.childControlWidth = true;
            inv.childControlHeight = true;
            inv.childForceExpandWidth = false;
            var invLayout = inventoryRoot.gameObject.AddComponent<LayoutElement>();
            invLayout.minHeight = 28;

            loadingLabel = MakeText(content.transform, "THE INK FLOWS…", 14, TextAnchor.MiddleLeft, Hex("333333"));
            var loadLayout = loadingLabel.gameObject.AddComponent<LayoutElement>();
            loadLayout.minHeight = 28;

            wildcardLabel = MakeText(content.transform, "", 16, TextAnchor.MiddleLeft, Hex("555555"));
            wildcardLabel.fontStyle = FontStyle.Italic;
            var wildLayout = wildcardLabel.gameObject.AddComponent<LayoutElement>();
            wildLayout.minHeight = 24;

            wildcardField = MakeField(content.transform);
            wildcardField.onValueChanged.AddListener(OnWildcardChanged);

            choiceRoot = Rt(New("Choices", content.transform));
            var choices = choiceRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            choices.spacing = 8f;
            choices.childControlWidth = true;
            choices.childControlHeight = true;
            choices.childForceExpandWidth = true;
            choices.childForceExpandHeight = false;

            playError = MakeText(content.transform, "", 14, TextAnchor.UpperLeft, Hex("7a2020"));
            var errLayout = playError.gameObject.AddComponent<LayoutElement>();
            errLayout.minHeight = 20;

            endRoot = New("Ending", content.transform);
            var endLayout = endRoot.AddComponent<VerticalLayoutGroup>();
            endLayout.spacing = 10f;
            endLayout.childAlignment = TextAnchor.UpperCenter;
            endLayout.childControlWidth = true;
            endLayout.childControlHeight = true;
            endLayout.padding = new RectOffset(0, 0, 18, 0);
            var endFit = endRoot.AddComponent<LayoutElement>();
            endFit.minHeight = 180;
            MakeText(endRoot.transform, "YOUR STORY ENDS HERE", 12, TextAnchor.MiddleCenter, Hex("353535"));
            endTitle = MakeText(endRoot.transform, "", 32, TextAnchor.MiddleCenter, Hex("8b0000"));
            endStats = MakeText(endRoot.transform, "", 14, TextAnchor.MiddleCenter, Hex("2e2e2e"));
            Text againLabel;
            Button again = MakeButton(endRoot.transform, "Play Again", 16, TextAnchor.MiddleCenter, 44, out againLabel);
            again.onClick.AddListener(PlayAgain);
            Text crossLabel;
            Button cross = MakeButton(endRoot.transform, "↩  Last crossroads", 15, TextAnchor.MiddleCenter, 40, out crossLabel);
            cross.onClick.AddListener(Restore);
            Text menuLabel;
            Button menu = MakeButton(endRoot.transform, "Main Menu", 15, TextAnchor.MiddleCenter, 40, out menuLabel);
            menu.onClick.AddListener(MainMenu);
        }

        void BuildLanding(Transform root)
        {
            var column = New("Column", root);
            var rt = Rt(column);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 0f);
            var layout = column.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            column.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var title = MakeText(column.transform, "I N K B O U N D", 54, TextAnchor.MiddleCenter, Hex("e0ddd8"));
            title.gameObject.AddComponent<LayoutElement>().minHeight = 80;

            var cards = New("Cards", column.transform);
            var cardRow = cards.AddComponent<HorizontalLayoutGroup>();
            cardRow.spacing = 18f;
            cardRow.childControlWidth = true;
            cardRow.childControlHeight = true;
            cardRow.childForceExpandWidth = true;
            cards.AddComponent<LayoutElement>().minHeight = 150;

            Text horrorLabel;
            Button horror = MakeButton(cards.transform, "", 22, TextAnchor.UpperLeft, 148, out horrorLabel);
            horrorLabel.text = "HORROR\n\nSomething waits in the dark.";
            horrorLabel.color = Hex("8b0000");
            Tint(horror, Hex("1a1a1a"), Hex("8b0000"));
            horror.onClick.AddListener(() => PickGenre("horror"));

            Text fantasyLabel;
            Button fantasy = MakeButton(cards.transform, "", 22, TextAnchor.UpperLeft, 148, out fantasyLabel);
            fantasyLabel.text = "FANTASY\n\nThe realm bends to your choices.";
            fantasyLabel.color = Hex("7b68ee");
            Tint(fantasy, Hex("1a1a1a"), Hex("7b68ee"));
            fantasy.onClick.AddListener(() => PickGenre("fantasy"));

            Text codexLabel;
            landingCodexButton = MakeButton(column.transform, "", 14, TextAnchor.MiddleCenter, 36, out codexLabel);
            landingCodexLabel = codexLabel;
            codexLabel.color = Hex("3a3a3a");
            Tint(landingCodexButton, new Color(0f, 0f, 0f, 0f), Hex("3a3a3a"));
            landingCodexButton.onClick.AddListener(OpenCodex);
        }

        void BuildSession(Transform root)
        {
            Text backLabel;
            Button back = MakeButton(root, "←  BACK", 14, TextAnchor.MiddleLeft, 32, out backLabel);
            Anchor(back.GetComponent<RectTransform>(), 0f, 1f, 0f, 1f, 24f, -56f, 140f, -20f);
            backLabel.color = Hex("3a3a3a");
            Tint(back, new Color(0f, 0f, 0f, 0f), Hex("3a3a3a"));
            back.onClick.AddListener(BackToLanding);

            var column = New("Column", root);
            var rt = Rt(column);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(420f, 0f);
            var layout = column.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            column.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sessionGenre = MakeText(column.transform, "", 18, TextAnchor.MiddleCenter, Hex("8b0000"));
            sessionGenre.gameObject.AddComponent<LayoutElement>().minHeight = 28;
            var question = MakeText(column.transform, "How long do you have?", 18, TextAnchor.MiddleCenter, Hex("444444"));
            question.gameObject.AddComponent<LayoutElement>().minHeight = 32;

            SessionInfo[] sessions = Sessions.All();
            for (int i = 0; i < sessions.Length; i++)
            {
                SessionInfo info = sessions[i];
                Text label;
                Button button = MakeButton(column.transform, "", 18, TextAnchor.MiddleLeft, 64, out label);
                label.text = info.Label + "\n" + info.Description;
                label.color = Hex("e0ddd8");
                Tint(button, Hex("181818"), Hex("e0ddd8"));
                button.onClick.AddListener(() => BeginSession(info.Id));
            }

            sessionLoading = MakeText(column.transform, "THE INK FLOWS…", 14, TextAnchor.MiddleCenter, Hex("333333"));
            sessionLoading.gameObject.AddComponent<LayoutElement>().minHeight = 28;
            sessionError = MakeText(column.transform, "", 14, TextAnchor.MiddleCenter, Hex("7a1a1a"));
            sessionError.gameObject.AddComponent<LayoutElement>().minHeight = 36;
        }

        void BuildCodex(Transform root)
        {
            var shade = MakeImage(root, "Shade", new Color(0f, 0f, 0f, 0.9f));
            Stretch(shade.rectTransform, 0f, 0f, 0f, 0f);
            var closer = shade.gameObject.AddComponent<Button>();
            closer.onClick.AddListener(CloseCodex);

            var card = MakeImage(root, "Card", Hex("0a0a0a"));
            Anchor(card.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, -230f, -260f, 230f, 260f);
            var blocker = card.gameObject.AddComponent<Button>();
            blocker.transition = Selectable.Transition.None;

            codexHeading = MakeText(card.transform, "◆  CODEX", 16, TextAnchor.MiddleLeft, Hex("7b68ee"));
            Anchor(codexHeading.rectTransform, 0f, 1f, 1f, 1f, 20f, -48f, -20f, -12f);
            Text closeLabel;
            Button close = MakeButton(card.transform, "×", 20, TextAnchor.MiddleCenter, 28, out closeLabel);
            Anchor(close.GetComponent<RectTransform>(), 1f, 1f, 1f, 1f, -48f, -46f, -12f, -12f);
            closeLabel.color = Hex("555555");
            Tint(close, new Color(0f, 0f, 0f, 0f), Hex("555555"));
            close.onClick.AddListener(CloseCodex);

            var viewport = MakeImage(card.transform, "CodexView", new Color(0f, 0f, 0f, 0f));
            Anchor(viewport.rectTransform, 0f, 0f, 1f, 1f, 12f, 12f, -12f, -56f);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var codexScroll = viewport.gameObject.AddComponent<ScrollRect>();
            codexScroll.horizontal = false;
            codexScroll.viewport = viewport.rectTransform;

            var content = New("CodexEntries", viewport.transform);
            codexList = Rt(content);
            codexList.anchorMin = new Vector2(0f, 1f);
            codexList.anchorMax = new Vector2(1f, 1f);
            codexList.pivot = new Vector2(0.5f, 1f);
            var entries = content.AddComponent<VerticalLayoutGroup>();
            entries.spacing = 12f;
            entries.padding = new RectOffset(8, 8, 4, 8);
            entries.childControlWidth = true;
            entries.childControlHeight = true;
            entries.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            codexScroll.content = codexList;
        }

        void OpenCodex()
        {
            Clear(codexList);
            Theme theme = ThemeFor();
            if (codexHeading != null) codexHeading.color = theme.Accent;
            if (codex.Count == 0)
            {
                MakeText(codexList, "No lore uncovered yet.", 16, TextAnchor.UpperLeft, Hex("2e2e2e")).fontStyle = FontStyle.Italic;
            }
            else
            {
                for (int i = codex.Count - 1; i >= 0; i--)
                {
                    Text line = MakeText(codexList, "\"" + codex[i].Text + "\"", 16, TextAnchor.UpperLeft, Hex("aaa8a0"));
                    line.fontStyle = FontStyle.Italic;
                    line.gameObject.AddComponent<LayoutElement>().minHeight = 24;
                    Text when = MakeText(codexList, codex[i].Date ?? "", 12, TextAnchor.UpperLeft, Hex("2a2a2a"));
                    when.gameObject.AddComponent<LayoutElement>().minHeight = 18;
                }
            }
            lorePingUntil = 0f;
            codexRoot.SetActive(true);
        }

        void CloseCodex()
        {
            codexRoot.SetActive(false);
        }

        GameObject Meter(Transform parent, string caption, out Text label, out Image fill)
        {
            var root = New(caption, parent);
            var layout = root.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var element = root.AddComponent<LayoutElement>();
            element.minWidth = 70;
            element.preferredWidth = 78;
            label = MakeText(root.transform, caption, 10, TextAnchor.MiddleRight, Dim());
            label.gameObject.AddComponent<LayoutElement>().minHeight = 12;
            var track = MakeImage(root.transform, "Track", Hex("141414"));
            track.gameObject.AddComponent<LayoutElement>().minHeight = 3;
            fill = MakeImage(track.transform, "Fill", Hex("3a8040"));
            Stretch(fill.rectTransform, 0f, 0f, 0f, 0f);
            fill.raycastTarget = false;
            return root;
        }

        InputField MakeField(Transform parent)
        {
            var image = MakeImage(parent, "Wildcard", new Color(0f, 0f, 0f, 0.2f));
            image.gameObject.AddComponent<LayoutElement>().minHeight = 40;
            var field = image.gameObject.AddComponent<InputField>();
            var text = MakeText(image.transform, "", 18, TextAnchor.MiddleLeft, Hex("e0ddd8"));
            Stretch(text.rectTransform, 10f, 6f, 10f, 6f);
            var placeholder = MakeText(image.transform, "Type your response…", 18, TextAnchor.MiddleLeft, Hex("282828"));
            Stretch(placeholder.rectTransform, 10f, 6f, 10f, 6f);
            field.textComponent = text;
            field.placeholder = placeholder;
            field.targetGraphic = image;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        Button MakeButton(Transform parent, string label, int size, TextAnchor anchor, float height, out Text text)
        {
            var border = MakeImage(parent, "Button", Hex("1e1e1e"));
            var buttonLayout = border.gameObject.AddComponent<LayoutElement>();
            buttonLayout.minHeight = height;
            buttonLayout.preferredHeight = height;
            var inner = MakeImage(border.transform, "Face", Hex("080808"));
            Stretch(inner.rectTransform, 1f, 1f, 1f, 1f);
            var button = border.gameObject.AddComponent<Button>();
            button.targetGraphic = border;
            text = MakeText(border.transform, label, size, anchor, Hex("e0ddd8"));
            Stretch(text.rectTransform, 14f, 8f, 14f, 8f);
            text.raycastTarget = false;
            return button;
        }

        void Tint(Button button, Color border, Color textColor)
        {
            var colors = button.colors;
            colors.normalColor = border;
            colors.highlightedColor = Color.Lerp(border, Color.white, 0.18f);
            colors.pressedColor = Color.Lerp(border, Color.white, 0.28f);
            colors.selectedColor = border;
            colors.disabledColor = new Color(border.r, border.g, border.b, 0.4f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.color = textColor;
        }

        Image MakeImage(Transform parent, string name, Color color)
        {
            var go = New(name, parent);
            var image = go.AddComponent<Image>();
            image.sprite = pixel;
            image.color = color;
            image.type = Image.Type.Simple;
            return image;
        }

        Text MakeText(Transform parent, string value, int size, TextAnchor anchor, Color color)
        {
            var go = New("Text", parent);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.text = value;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        GameObject New(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static RectTransform Rt(GameObject go)
        {
            return go.GetComponent<RectTransform>();
        }

        static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void Anchor(RectTransform rt, float minX, float minY, float maxX, float maxY, float xMin, float yMin, float xMax, float yMax)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(xMin, yMin);
            rt.offsetMax = new Vector2(xMax, yMax);
        }

        static void SetBar(RectTransform rt, float amount)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void Clear(RectTransform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }

        static Color Dim()
        {
            return Hex("2a2a2a");
        }

        static Color Hex(string html)
        {
            Color color;
            if (ColorUtility.TryParseHtmlString("#" + html, out color)) return color;
            return Color.white;
        }

        static Color FromHsl(float h, float s, float l)
        {
            float c = (1f - Mathf.Abs(2f * l - 1f)) * s;
            float hp = h / 60f;
            while (hp < 0f) hp += 6f;
            hp = hp % 6f;
            float x = c * (1f - Mathf.Abs(hp % 2f - 1f));
            float r = 0f;
            float g = 0f;
            float b = 0f;
            if (hp < 1f) { r = c; g = x; }
            else if (hp < 2f) { r = x; g = c; }
            else if (hp < 3f) { g = c; b = x; }
            else if (hp < 4f) { g = x; b = c; }
            else if (hp < 5f) { r = x; b = c; }
            else { r = c; b = x; }
            float m = l - c * 0.5f;
            return new Color(r + m, g + m, b + m, 1f);
        }

        Sprite MakePixel()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        }

        Sprite MakeVignette()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - center) / center;
                    float ny = (y - center) / center;
                    float radius = Mathf.Sqrt(nx * nx * 0.72f + ny * ny);
                    float alpha = Mathf.InverseLerp(0.45f, 1.15f, radius);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha)));
                }
            }
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
