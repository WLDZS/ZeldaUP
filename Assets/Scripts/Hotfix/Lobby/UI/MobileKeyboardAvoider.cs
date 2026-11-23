using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Zelda.Client
{
    internal sealed class MobileKeyboardAvoider
    {
        private RectTransform raisedForm;
        private float restingFormY;
#if UNITY_ANDROID && !UNITY_EDITOR
        private volatile float androidKeyboardOverlap;
        private volatile bool readingKeyboardInsets;
        private float nextKeyboardInsetRead;
#endif

        internal void Update(GameObject activeForm)
        {
            GameObject selected = EventSystem.current?.currentSelectedGameObject;
            var input = selected != null ? selected.GetComponent<TMP_InputField>() : null;
            if (input == null || !input.isFocused || input.touchScreenKeyboard?.active != true)
            {
                Restore();
                return;
            }

            var form = (RectTransform)activeForm.transform;
            if (input.transform.parent != form)
            {
                Restore();
                return;
            }

            KeepInputVisible(input, form, KeyboardTop(), Screen.safeArea);
        }

        private void KeepInputVisible(TMP_InputField input, RectTransform form, float keyboardTop, Rect safeArea)
        {
            if (raisedForm != form) Restore();
            if (keyboardTop <= safeArea.yMin)
            {
                Restore();
                return;
            }

            var field = (RectTransform)input.transform;
            float scale = form.parent.lossyScale.y;
            if (scale <= 0f) return;
            var position = form.anchoredPosition;
            float restY = raisedForm != null ? restingFormY : position.y;
            float offset = (position.y - restY) * scale;
            float bottom = field.TransformPoint(0f, field.rect.yMin, 0f).y - offset;
            float top = field.TransformPoint(0f, field.rect.yMax, 0f).y - offset;
            float padding = Mathf.Clamp((safeArea.yMax - keyboardTop - (top - bottom)) * .5f, 0f, 12f * scale);
            float lift = Mathf.Clamp(keyboardTop + padding - bottom, 0f, Mathf.Max(0f, safeArea.yMax - padding - top));

            // LoginCanvas is an overlay, so its world Y coordinates are screen pixels.
            raisedForm = form;
            restingFormY = restY;
            position.y = restY + lift / scale;
            if (!Mathf.Approximately(position.y, form.anchoredPosition.y))
                form.anchoredPosition = position;
        }

        internal void Restore()
        {
            if (raisedForm == null) return;
            var position = raisedForm.anchoredPosition;
            position.y = restingFormY;
            raisedForm.anchoredPosition = position;
            raisedForm = null;
        }

        private float KeyboardTop()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // TouchScreenKeyboard.area is empty on Android. Read the keyboard inset
            // relative to Unity's surface so a resized window is not moved twice.
            if (!readingKeyboardInsets && Time.unscaledTime >= nextKeyboardInsetRead)
            {
                nextKeyboardInsetRead = Time.unscaledTime + .05f;
                readingKeyboardInsets = true;
                UnityEngine.Android.AndroidApplication.InvokeOnUIThread(() =>
                {
                    try { androidKeyboardOverlap = ReadAndroidKeyboardOverlap(); }
                    finally { readingKeyboardInsets = false; }
                });
            }

            return androidKeyboardOverlap * Screen.height;
#else
            return TouchScreenKeyboard.area.yMax;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static float ReadAndroidKeyboardOverlap()
        {
            var player = UnityEngine.Android.AndroidApplication.unityPlayer;
            if (player == null) return 0f;
            using var surface = player.Call<AndroidJavaObject>("getView");
            if (surface == null) return 0f;
            using var root = surface.Call<AndroidJavaObject>("getRootView");
            using var viewCompat = new AndroidJavaClass("androidx.core.view.ViewCompat");
            using var insets = viewCompat.CallStatic<AndroidJavaObject>("getRootWindowInsets", root);
            if (insets == null) return 0f;
            using var insetType = new AndroidJavaClass("androidx.core.view.WindowInsetsCompat$Type");
            using var keyboard = insets.Call<AndroidJavaObject>("getInsets", insetType.CallStatic<int>("ime"));
            int keyboardHeight = keyboard.Get<int>("bottom");
            int surfaceHeight = surface.Call<int>("getHeight");
            if (keyboardHeight <= 0 || surfaceHeight <= 0) return 0f;

            using var visible = new AndroidJavaObject("android.graphics.Rect");
            if (!surface.Call<bool>("getGlobalVisibleRect", visible)) return 0f;
            int windowHeight = root.Call<int>("getHeight");
            using var androidVersion = new AndroidJavaClass("android.os.Build$VERSION");
            if (androidVersion.GetStatic<int>("SDK_INT") >= 30)
            {
                var activity = UnityEngine.Android.AndroidApplication.currentActivity;
                if (activity == null) return 0f;
                using var windowManager = activity.Call<AndroidJavaObject>("getWindowManager");
                using var metrics = windowManager.Call<AndroidJavaObject>("getCurrentWindowMetrics");
                using var bounds = metrics.Call<AndroidJavaObject>("getBounds");
                windowHeight = bounds.Call<int>("height");
            }

            int keyboardTop = windowHeight - keyboardHeight;
            return Math.Clamp((float)(visible.Get<int>("bottom") - keyboardTop) / surfaceHeight, 0f, 1f);
        }
#endif
    }
}
