using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.Tags;
using HMUI;
using ServerBrowser.UI.Toolkit.Components;
using ServerBrowser.UI.Toolkit.Wrappers;
using ServerBrowser.Util;
using UnityEngine;
using UnityEngine.UI;

namespace ServerBrowser.UI.Toolkit
{
    public class LayoutContainer
    {
        public const int UiLayer = 5;

        public readonly LayoutBuilder Builder;
        public readonly Transform Transform;
        public readonly GameObject GameObject;
        public readonly LayoutElement? LayoutElement;
        public readonly RectTransform RectTransform;

        public LayoutContainer(LayoutBuilder builder, Transform transform, bool isLayoutElement = true)
        {
            Builder = builder;
            Transform = transform;
            GameObject = transform.gameObject;
            if (isLayoutElement)
                LayoutElement = GameObject.GetOrAddComponent<LayoutElement>();
            RectTransform = (transform as RectTransform)!;
        }

        public float PreferredWidth
        {
            get
            {
                if (LayoutElement != null)
                    return LayoutElement.preferredWidth;
                return RectTransform.sizeDelta.x;
            }
            set
            {
                if (LayoutElement != null)
                    LayoutElement.preferredWidth = value;
                else
                    RectTransform.sizeDelta = new Vector2(value, RectTransform.sizeDelta.y);
            }
        }

        public float PreferredHeight
        {
            get
            {
                if (LayoutElement != null)
                    return LayoutElement.preferredHeight;
                return RectTransform.sizeDelta.y;
            }
            set
            {
                if (LayoutElement != null)
                    LayoutElement.preferredHeight = value;
                else
                    RectTransform.sizeDelta = new Vector2(RectTransform.sizeDelta.x, value);
            }
        }

        public static Transform CreateSpacer(Transform parent, float width = 0f, float height = 0f)
        {
            var gameObject = new GameObject("Spacer")
            {
                layer = UiLayer
            };
            gameObject.transform.SetParent(parent, false);
            var layoutElement = gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredHeight = height;
            layoutElement.preferredWidth = width;
            (layoutElement.transform as RectTransform)!.sizeDelta = new Vector2(width, height);
            return gameObject.transform;
        }

        public Transform InsertParentMargin(float width, float height) => CreateSpacer(Transform.parent, width, height);
        public Transform InsertMargin(float width, float height) => CreateSpacer(Transform, width, height);

        public LayoutContainer AddLayoutGroup<T>(string name,
            ContentSizeFitter.FitMode horizontalFit = ContentSizeFitter.FitMode.Unconstrained,
            ContentSizeFitter.FitMode verticalFit = ContentSizeFitter.FitMode.Unconstrained,
            Vector2? pivotPoint = null, RectOffset? padding = null, TextAnchor childAlignment = TextAnchor.UpperLeft,
            bool expandChildWidth = false, bool expandChildHeight = false, bool isLayoutElement = true) where T : LayoutGroup
        {
            var gameObject = new GameObject(name)
            {
                layer = UiLayer
            };

            gameObject.transform.SetParent(Transform, false);

            var layoutGroup = gameObject.AddComponent<T>();
            layoutGroup.childAlignment = childAlignment;

            padding ??= new RectOffset(0, 0, 0, 0);
            layoutGroup.padding = padding;

            var layoutType = layoutGroup.GetType();

            if (layoutType == typeof(StackLayoutGroup))
            {
                var stackLayoutGroup = (layoutGroup as StackLayoutGroup)!;
                stackLayoutGroup.childForceExpandWidth = expandChildWidth;
                stackLayoutGroup.childForceExpandHeight = expandChildHeight;
            }
            else if (layoutType == typeof(HorizontalOrVerticalLayoutGroup))
            {
                var horizontalOrVerticalLayoutGroup = (layoutGroup as HorizontalOrVerticalLayoutGroup)!;
                horizontalOrVerticalLayoutGroup.childForceExpandWidth = expandChildWidth;
                horizontalOrVerticalLayoutGroup.childForceExpandHeight = expandChildHeight;
            }

            var contentSizeFitter = gameObject.AddComponent<ContentSizeFitter>();
            contentSizeFitter.verticalFit = verticalFit;
            contentSizeFitter.horizontalFit = horizontalFit;

            var rectTransform = (gameObject.transform as RectTransform)!;
            rectTransform.anchorMin = new Vector2(0, 0);
            rectTransform.anchorMax = new Vector2(1, 1);
            rectTransform.sizeDelta = new Vector2(0, 0);
            rectTransform.pivot = pivotPoint ?? new Vector2(0.5f, 0.5f);

            return new LayoutContainer(Builder, gameObject.transform, isLayoutElement);
        }

        public LayoutContainer AddVerticalLayoutGroup(string name,
            ContentSizeFitter.FitMode horizontalFit = ContentSizeFitter.FitMode.Unconstrained,
            ContentSizeFitter.FitMode verticalFit = ContentSizeFitter.FitMode.Unconstrained,
            Vector2? pivotPoint = null, RectOffset? padding = null, TextAnchor childAlignment = TextAnchor.UpperLeft,
            bool expandChildWidth = false, bool expandChildHeight = false, bool isLayoutElement = true)
            => AddLayoutGroup<VerticalLayoutGroup>(name, horizontalFit, verticalFit, pivotPoint, padding,
                childAlignment, expandChildWidth, expandChildHeight, isLayoutElement);

        public LayoutContainer AddHorizontalLayoutGroup(string name,
            ContentSizeFitter.FitMode horizontalFit = ContentSizeFitter.FitMode.Unconstrained,
            ContentSizeFitter.FitMode verticalFit = ContentSizeFitter.FitMode.Unconstrained,
            Vector2? pivotPoint = null, RectOffset? padding = null, TextAnchor childAlignment = TextAnchor.UpperLeft,
            bool expandChildWidth = false, bool expandChildHeight = false, bool isLayoutElement = true)
            => AddLayoutGroup<HorizontalLayoutGroup>(name, horizontalFit, verticalFit, pivotPoint, padding,
                childAlignment, expandChildWidth, expandChildHeight, isLayoutElement);

        public ImageView SetBackground(string backgroundType, bool noSkew = true, bool raycastTarget = true)
        {
            var bg = GameObject.GetOrAddComponent<Backgroundable>();
            bg.ApplyBackground(backgroundType);
            var imageView = bg.GetComponent<ImageView>();
            imageView.raycastTarget = raycastTarget;
            if (noSkew)
            {
                imageView.enabled = false;
                imageView._skew = 0f;
                imageView.enabled = true;
            }

            return imageView;
        }

        public TkButton AddButton(string text, bool primary = false, float preferredWidth = -1f,
            float preferredHeight = -1f)
        {
            var bsmlButton = primary ? new PrimaryButtonTag() : new ButtonTag();
            var gameObject = bsmlButton.CreateObject(Transform);

            var button = new TkButton(gameObject);
            button.SetText(text);
            button.SetOuterPadding(4, 2);
            button.SetInternalPadding(3, 3, 0, 0);
            button.SetWidth(preferredWidth);
            button.SetHeight(preferredHeight);
            return button;
        }

        public TkVerticalLayoutScrollView AddVerticalLayoutScrollView()
        {
            var scrollView = Builder.CreateComponent<TkVerticalLayoutScrollView>();
            scrollView.AddToContainer(this);
            return scrollView;
        }

        internal TkMasterServerCell AddMasterServerCell()
        {
            var serverCell = Builder.CreateComponent<TkMasterServerCell>();
            serverCell.AddToContainer(this);
            return serverCell;
        }

    }
}
