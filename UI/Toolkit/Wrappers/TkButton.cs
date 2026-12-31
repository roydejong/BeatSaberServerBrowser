using System;
using BeatSaberMarkupLanguage;
using HMUI;
using ServerBrowser.Assets;
using ServerBrowser.Util;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ServerBrowser.UI.Toolkit.Wrappers
{
    public class TkButton
    {
        public readonly GameObject GameObject;

        private readonly NoTransitionsButton _button;
        private readonly TextMeshProUGUI _text;
        private readonly StackLayoutGroup _baseLayout;
        private readonly Transform _contentTransform;
        private readonly LayoutElement _layoutElement;
        private readonly StackLayoutGroup _contentLayout;



        public event Action<NoTransitionsButton.SelectionState>? ButtonStateChangedEvent;

        public TkButton(GameObject gameObject)
        {
            GameObject = gameObject;

            _button = gameObject.GetComponent<NoTransitionsButton>();
            _text = gameObject.GetComponentInChildren<TextMeshProUGUI>();
            _baseLayout = gameObject.GetComponent<StackLayoutGroup>();
            _contentTransform = gameObject.transform.Find("Content");
            _layoutElement = gameObject.GetOrAddComponent<LayoutElement>();
            _contentLayout = _contentTransform.GetComponent<StackLayoutGroup>();

            // Add a sub horizontal layout group so we can have icons positioned to the left of the text
            var innerGameObject = new GameObject("ContentInner")
            {
                layer = LayoutContainer.UiLayer
            };
            innerGameObject.transform.SetParent(_contentTransform, false);
            var layoutGroup = innerGameObject.AddComponent<HorizontalLayoutGroup>();
            layoutGroup.childForceExpandHeight = false;
            layoutGroup.childForceExpandWidth = false;
            layoutGroup.childAlignment = TextAnchor.MiddleCenter;
            _contentTransform = innerGameObject.transform;
            _text.transform.SetParent(_contentTransform, false);

            var contentSizeFitter = innerGameObject.AddComponent<ContentSizeFitter>();
            contentSizeFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

            // Add hover effect
            _button.selectionStateDidChangeEvent += HandleButtonSelectionStateChange;
        }

        private void HandleButtonSelectionStateChange(NoTransitionsButton.SelectionState state)
        {
            // We have re-parented the text, which means we need to manually set the color on hover state
            _text.color =
                state is NoTransitionsButton.SelectionState.Highlighted or NoTransitionsButton.SelectionState.Pressed
                    ? BssbColors.White
                    : BssbColors.InactiveGray;
            // Event
            ButtonStateChangedEvent?.Invoke(state);
        }

        public void SetText(string text)
            => _text.SetText(text);

        public void SetOuterPadding(int left, int right, int top, int bottom)
            => _baseLayout.padding = new RectOffset(left, right, top, bottom);

        public void SetOuterPadding(int horizontal, int vertical)
            => _baseLayout.padding = new RectOffset(horizontal, horizontal, vertical, vertical);

        public void SetInternalPadding(int left, int right, int top, int bottom)
            => _contentLayout.padding = new(left, right, top, bottom);

        public void SetWidth(float width)
            => _layoutElement.preferredWidth = width;

        public void SetHeight(float height)
            => _layoutElement.preferredHeight = height;

        public void AddClickHandler(UnityAction action)
            => _button.onClick.AddListener(action);

        public void RemoveClickHandler(UnityAction action)
            => _button.onClick.RemoveListener(action);

        public void DisableSkew()
        {
            foreach (var image in _button.gameObject.GetComponentsInChildren<ImageView>())
            {
                image.enabled = false;
                image._skew = 0f;
                image.enabled = true;
            }
        }

    }
}
