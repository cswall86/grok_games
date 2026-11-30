using System;
using System.Collections;

namespace UnityEngine
{
    public class Object
    {
        public static void Destroy(Object obj) { }
        public static T FindAnyObjectByType<T>() where T : Object { return null; }
        public string name;
        public HideFlags hideFlags;
    }

    public enum HideFlags { None = 0 }

    public class Component : Object
    {
        public GameObject gameObject { get { return null; } }
        public Transform transform { get { return null; } }
        public T GetComponent<T>() { return default; }
        public T GetComponentInChildren<T>() { return default; }
    }

    public class Behaviour : Component
    {
        public bool enabled;
    }

    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) { return null; }
        public void StopCoroutine(Coroutine routine) { }
    }

    public class ScriptableObject : Object
    {
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class CreateAssetMenuAttribute : Attribute
    {
        public string fileName;
        public string menuName;
    }

    [AttributeUsage(AttributeTargets.Field)]
    public class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string tooltip) { }
    }

    public class GameObject : Object
    {
        public GameObject(string name) { }
        public GameObject(string name, params Type[] components) { }
        public Transform transform { get { return null; } }
        public T AddComponent<T>() where T : Component { return null; }
        public T GetComponent<T>() { return default; }
        public void SetActive(bool value) { }
        public bool activeInHierarchy { get { return true; } }
    }

    public class Transform : Component
    {
        public int childCount { get { return 0; } }
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public Transform GetChild(int index) { return null; }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin;
        public Vector2 anchorMax;
        public Vector2 pivot;
        public Vector2 offsetMin;
        public Vector2 offsetMax;
        public Vector2 sizeDelta;
        public Vector3 localEulerAngles;
    }

    public struct Vector2
    {
        public float x;
        public float y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0f, 0f); } }
        public static Vector2 one { get { return new Vector2(1f, 1f); } }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
    }

    public struct Rect
    {
        public Rect(float x, float y, float width, float height) { }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1f, 1f, 1f, 1f); } }
        public static Color Lerp(Color a, Color b, float t) { return a; }
        public static bool operator ==(Color a, Color b) { return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a; }
        public static bool operator !=(Color a, Color b) { return !(a == b); }
        public override bool Equals(object obj) { return obj is Color other && this == other; }
        public override int GetHashCode() { return r.GetHashCode(); }
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string html, out Color color)
        {
            color = Color.white;
            return true;
        }
    }

    public class Coroutine { }

    public class Texture2D : Object
    {
        public Texture2D(int width, int height, TextureFormat format, bool mipChain) { }
        public void SetPixel(int x, int y, Color color) { }
        public void Apply() { }
        public TextureWrapMode wrapMode;
    }

    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Clamp }

    public class Sprite : Object
    {
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit) { return null; }
    }

    public class Font : Object { }

    public enum FontStyle { Normal, Italic }

    public static class Resources
    {
        public static T GetBuiltinResource<T>(string path) where T : Object { return null; }
    }

    public static class Application
    {
        public static string persistentDataPath { get { return "/tmp"; } }
    }

    public static class Mathf
    {
        public static float Abs(float v) { return v < 0f ? -v : v; }
        public static float Sin(float v) { return 0f; }
        public static float Sqrt(float v) { return 0f; }
        public static float Clamp01(float v) { return v; }
        public static float InverseLerp(float a, float b, float v) { return 0f; }
    }

    public static class Time
    {
        public static float unscaledTime { get { return 0f; } }
    }

    public class WaitForSeconds
    {
        public WaitForSeconds(float seconds) { }
    }

    public class Canvas : Behaviour
    {
        public RenderMode renderMode;
        public static void ForceUpdateCanvases() { }
    }

    public enum RenderMode { ScreenSpaceOverlay }

    public class CanvasScaler : Behaviour
    {
        public ScaleMode uiScaleMode;
        public Vector2 referenceResolution;
        public float matchWidthOrHeight;
        public enum ScaleMode { ScaleWithScreenSize }
    }
}

namespace UnityEngine.EventSystems
{
    public class EventSystem : UnityEngine.MonoBehaviour { }
}

namespace UnityEngine.InputSystem.Controls
{
    public class KeyControl
    {
        public bool wasPressedThisFrame { get { return false; } }
    }
}

namespace UnityEngine.InputSystem
{
    public class Keyboard
    {
        public static Keyboard current { get { return null; } }
        public Controls.KeyControl enterKey { get { return null; } }
    }
}

namespace UnityEngine.InputSystem.UI
{
    public class InputSystemUIInputModule : UnityEngine.MonoBehaviour
    {
        public void AssignDefaultActions() { }
    }
}

namespace UnityEngine.Networking
{
    public class UnityWebRequest : IDisposable
    {
        public enum Result { Success, ProtocolError, ConnectionError }

        public UnityWebRequest(string url, string method) { }
        public UploadHandler uploadHandler;
        public DownloadHandler downloadHandler;
        public Result result;
        public long responseCode;
        public int timeout;
        public void SetRequestHeader(string name, string value) { }
        public System.Collections.IEnumerator SendWebRequest() { return null; }
        public void Dispose() { }
    }

    public class UploadHandler { }
    public class UploadHandlerRaw : UploadHandler
    {
        public UploadHandlerRaw(byte[] data) { }
    }

    public class DownloadHandler
    {
        public string text { get { return ""; } }
    }

    public class DownloadHandlerBuffer : DownloadHandler { }
}

namespace UnityEngine.UI
{
    public class Graphic : UnityEngine.Component
    {
        public Color color;
        public bool raycastTarget;
        public RectTransform rectTransform { get { return null; } }
    }

    public class MaskableGraphic : Graphic { }

    public class Image : MaskableGraphic
    {
        public Sprite sprite;
        public Type type;
        public new RectTransform rectTransform { get { return null; } }
        public enum Type { Simple }
    }

    public enum TextAnchor { UpperLeft, MiddleLeft, MiddleCenter, MiddleRight, UpperCenter }

    public enum HorizontalWrapMode { Wrap }
    public enum VerticalWrapMode { Overflow }

    public class Text : MaskableGraphic
    {
        public Font font;
        public int fontSize;
        public FontStyle fontStyle;
        public TextAnchor alignment;
        public string text;
        public HorizontalWrapMode horizontalOverflow;
        public VerticalWrapMode verticalOverflow;
        public float lineSpacing;
        public new RectTransform rectTransform { get { return null; } }
    }

    public class Button : Selectable
    {
        public ButtonClickedEvent onClick { get { return null; } }
        public Graphic targetGraphic;
        public class ButtonClickedEvent
        {
            public void AddListener(Action action) { }
        }
    }

    public class Selectable : UnityEngine.Component
    {
        public ColorBlock colors;
        public Transition transition;
        public enum Transition { None, ColorTint }
    }

    public struct ColorBlock
    {
        public Color normalColor;
        public Color highlightedColor;
        public Color pressedColor;
        public Color selectedColor;
        public Color disabledColor;
        public float fadeDuration;
        public float colorMultiplier;
    }

    public class InputField : Selectable
    {
        public Text textComponent;
        public Graphic placeholder;
        public Graphic targetGraphic;
        public string text;
        public bool isFocused { get { return false; } }
        public LineType lineType;
        public OnChangeEvent onValueChanged { get { return null; } }
        public enum LineType { SingleLine }
        public class OnChangeEvent
        {
            public void AddListener(Action<string> action) { }
        }
    }

    public class ScrollRect : UnityEngine.Component
    {
        public bool horizontal;
        public bool vertical;
        public MovementType movementType;
        public float scrollSensitivity;
        public RectTransform viewport;
        public RectTransform content;
        public float verticalNormalizedPosition;
        public enum MovementType { Clamped }
    }

    public class Mask : UnityEngine.Component
    {
        public bool showMaskGraphic;
    }

    public class GraphicRaycaster : UnityEngine.Component { }

    public class LayoutElement : UnityEngine.Component
    {
        public float minHeight;
        public float preferredHeight;
        public float minWidth;
        public float preferredWidth;
        public float flexibleWidth;
    }

    public class HorizontalOrVerticalLayoutGroup : UnityEngine.Component
    {
        public RectOffset padding;
        public float spacing;
        public TextAnchor childAlignment;
        public bool childControlWidth;
        public bool childControlHeight;
        public bool childForceExpandWidth;
        public bool childForceExpandHeight;
    }

    public class HorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class VerticalLayoutGroup : HorizontalOrVerticalLayoutGroup { }

    public class ContentSizeFitter : UnityEngine.Component
    {
        public FitMode horizontalFit;
        public FitMode verticalFit;
        public enum FitMode { Unconstrained, PreferredSize }
    }

    public class RectOffset
    {
        public RectOffset(int left, int right, int top, int bottom) { }
    }
}
