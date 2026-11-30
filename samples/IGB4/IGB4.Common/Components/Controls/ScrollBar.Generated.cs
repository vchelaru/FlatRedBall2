//Code for Controls/ScrollBar (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components.Controls;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ScrollBar", FormsType = typeof(global::Gum.Forms.Controls.ScrollBar))]
partial class ScrollBar : global::Gum.Forms.Controls.ScrollBar
{
    #if UNITY_5_3_OR_NEWER && !GUM_NO_UNITY_ENGINE
    [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    #else
    [global::System.Runtime.CompilerServices.ModuleInitializer]
    #endif
    public static void RegisterRuntimeType()
    {
        var template = new global::Gum.Forms.VisualTemplate((vm, createForms) =>
        {
            var visual = new global::Gum.GueDeriving.ContainerRuntime();
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ScrollBar");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ScrollBar(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ScrollBar)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.ScrollBar)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ScrollBar", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ScrollBarCategory
    {
    }
    public enum OrientationCategory
    {
        Vertical,
        Horizontal,
    }

    private ScrollBarCategory? _scrollBarCategoryState;
    public ScrollBarCategory? ScrollBarCategoryState
    {
        get => _scrollBarCategoryState;
        set
        {
            _scrollBarCategoryState = value;
        }
    }

    private OrientationCategory? _orientationCategoryState;
    public OrientationCategory? OrientationCategoryState
    {
        get => _orientationCategoryState;
        set
        {
            _orientationCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case OrientationCategory.Vertical:
                        this.DownButtonInstance.Visual.Rotation = -90f;
                        this.DownButtonInstance.Visual.X = 0f;
                        this.DownButtonInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
                        this.DownButtonInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
                        this.DownButtonInstance.Visual.Y = 0f;
                        this.DownButtonInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
                        this.DownButtonInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
                        this.Visual.Height = 0f;
                        this.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.Visual.Width = 24f;
                        this.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
                        this.ThumbInstance.Visual.Height = 32f;
                        this.ThumbInstance.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
                        this.ThumbInstance.Visual.Width = 0f;
                        this.ThumbInstance.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.TrackInstance.Height = -48f;
                        this.TrackInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.TrackInstance.Width = 0f;
                        this.TrackInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.UpButtonInstance.Visual.Rotation = 90f;
                        this.UpButtonInstance.Visual.X = 0f;
                        this.UpButtonInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
                        this.UpButtonInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
                        this.UpButtonInstance.Visual.Y = 0f;
                        this.UpButtonInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;
                        this.UpButtonInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
                        break;
                    case OrientationCategory.Horizontal:
                        this.DownButtonInstance.Visual.Rotation = 0f;
                        this.DownButtonInstance.Visual.X = -0f;
                        this.DownButtonInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
                        this.DownButtonInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
                        this.DownButtonInstance.Visual.Y = 0f;
                        this.DownButtonInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
                        this.DownButtonInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
                        this.Visual.Height = 24f;
                        this.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
                        this.Visual.Width = 0f;
                        this.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.ThumbInstance.Visual.Height = 0f;
                        this.ThumbInstance.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.ThumbInstance.Visual.Width = 32f;
                        this.ThumbInstance.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
                        this.TrackInstance.Height = 0f;
                        this.TrackInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.TrackInstance.Width = -48f;
                        this.TrackInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
                        this.UpButtonInstance.Visual.Rotation = -180f;
                        this.UpButtonInstance.Visual.X = 0f;
                        this.UpButtonInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
                        this.UpButtonInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
                        this.UpButtonInstance.Visual.Y = 0f;
                        this.UpButtonInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
                        this.UpButtonInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
                        break;
                }
            }
        }
    }
    public ButtonIcon UpButtonInstance { get; protected set; }
    public ButtonIcon DownButtonInstance { get; protected set; }
    public ContainerRuntime TrackInstance { get; protected set; }
    public NineSliceRuntime TrackBackground { get; protected set; }
    public ButtonStandard ThumbInstance { get; protected set; }

    public ScrollBar(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ScrollBar() : base(new ContainerRuntime())
    {

        var wasSuspended = global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended;
        global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = true;
        try
        {
            var elementSave = GetGumElementSave();
            if (elementSave != null)
            {
                this.Visual.Tag = elementSave;
                this.Visual.ElementSave = elementSave;
                global::GumRuntime.ElementSaveExtensions.AddStatesAndCategoriesRecursivelyToGue(this.Visual, elementSave);
            }
            if (this.Visual.ElementSave != null)
            {
                ((global::Gum.GueDeriving.ContainerRuntime)this.Visual).IsRenderTarget = false;
                 
            }
            this.Visual.Height = 0f;
            this.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
            this.Visual.Width = 24f;

            InitializeInstances();

            ApplyDefaultVariables();
            AssignParents();
            if (elementSave != null)
            {
                var referenceGraph = global::GumRuntime.VariableReferenceGraph.GetFor(elementSave);
                if (referenceGraph.HasRows) referenceGraph.ApplyAll(elementSave, this.Visual);
            }
            this.Visual.AfterFullCreation();
            ReactToGeneratedVisual();
        }
        finally
        {
            global::Gum.Wireframe.GraphicalUiElement.IsAllLayoutSuspended = wasSuspended;
        }
        if (!wasSuspended)
        {
            this.Visual.UpdateFontRecursive();
            this.Visual.UpdateLayout();
            this.Visual.ReevaluateLiveLayoutReferences();
        }
        CustomInitialize();
    }
    protected virtual void InitializeInstances()
    {
        UpButtonInstance = new IGB4.Components.Controls.ButtonIcon();
        UpButtonInstance.Visual.Tag = this.Visual.ElementSave?.GetInstance("UpButtonInstance");
        UpButtonInstance.Visual.ElementGueContainingThis = this.Visual;
        UpButtonInstance.Name = "UpButtonInstance";
        DownButtonInstance = new IGB4.Components.Controls.ButtonIcon();
        DownButtonInstance.Visual.Tag = this.Visual.ElementSave?.GetInstance("DownButtonInstance");
        DownButtonInstance.Visual.ElementGueContainingThis = this.Visual;
        DownButtonInstance.Name = "DownButtonInstance";
        TrackInstance = new global::Gum.GueDeriving.ContainerRuntime();
        TrackInstance.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (TrackInstance.ElementSave != null) TrackInstance.AddStatesAndCategoriesRecursivelyToGue(TrackInstance.ElementSave);
        if (TrackInstance.ElementSave != null)
        {
            this.TrackInstance.IsRenderTarget = false;
        }
        TrackInstance.AfterFullCreation();
        TrackInstance.Tag = this.Visual.ElementSave?.GetInstance("TrackInstance");
        TrackInstance.ElementGueContainingThis = this.Visual;
        TrackInstance.Name = "TrackInstance";
        TrackBackground = new global::Gum.GueDeriving.NineSliceRuntime();
        TrackBackground.ElementSave = ObjectFinder.Self.GetStandardElement("NineSlice");
        if (TrackBackground.ElementSave != null) TrackBackground.AddStatesAndCategoriesRecursivelyToGue(TrackBackground.ElementSave);
        if (TrackBackground.ElementSave != null)
        {
            this.TrackBackground.Animate = false;
            this.TrackBackground.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.TrackBackground.Height = 64f;
            this.TrackBackground.SourceFileName = @"";
            this.TrackBackground.Width = 64f;
        }
        TrackBackground.AfterFullCreation();
        TrackBackground.Tag = this.Visual.ElementSave?.GetInstance("TrackBackground");
        TrackBackground.ElementGueContainingThis = this.Visual;
        TrackBackground.Name = "TrackBackground";
        ThumbInstance = new IGB4.Components.Controls.ButtonStandard();
        ThumbInstance.Visual.Tag = this.Visual.ElementSave?.GetInstance("ThumbInstance");
        ThumbInstance.Visual.ElementGueContainingThis = this.Visual;
        ThumbInstance.Name = "ThumbInstance";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        UpButtonInstance = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<ButtonIcon>(this.Visual,"UpButtonInstance");
        DownButtonInstance = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<ButtonIcon>(this.Visual,"DownButtonInstance");
        TrackInstance = this.Visual?.GetGraphicalUiElementByName("TrackInstance") as global::Gum.GueDeriving.ContainerRuntime;
        TrackBackground = this.Visual?.GetGraphicalUiElementByName("TrackBackground") as global::Gum.GueDeriving.NineSliceRuntime;
        ThumbInstance = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<ButtonStandard>(this.Visual,"ThumbInstance");
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/ScrollBar");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.UpButtonInstance.Visual);
        this.Visual.AddChild(this.DownButtonInstance.Visual);
        this.Visual.AddChild(this.TrackInstance);
        TrackInstance.AddChild(TrackBackground);
        TrackInstance.AddChild(ThumbInstance.Visual);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.UpButtonInstance.IconCategory = IGB4.Components.Elements.Icon.IconCategory.Arrow1;
        this.UpButtonInstance.Visual.Height = 24f;
        this.UpButtonInstance.Visual.Rotation = 90f;
        this.UpButtonInstance.Visual.Width = 24f;
        this.UpButtonInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.UpButtonInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Top;

        this.DownButtonInstance.IconCategory = IGB4.Components.Elements.Icon.IconCategory.Arrow1;
        this.DownButtonInstance.Visual.Height = 24f;
        this.DownButtonInstance.Visual.Rotation = -90f;
        this.DownButtonInstance.Visual.Width = 24f;
        this.DownButtonInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.DownButtonInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Bottom;
        this.DownButtonInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.TrackInstance.Height = -48f;
        this.TrackInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.TrackInstance.Width = 0f;
        this.TrackInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.TrackInstance.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TrackInstance.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.TrackInstance.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TrackInstance.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.TrackBackground.Blue = 130;
        this.TrackBackground.Green = 130;
        this.TrackBackground.Height = 0f;
        this.TrackBackground.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.TrackBackground.Red = 130;
        this.TrackBackground.SourceFileName = @"UISpriteSheet.png";
        this.TrackBackground.TextureAddress = global::Gum.Managers.TextureAddress.Custom;
        this.TrackBackground.TextureHeight = 24;
        this.TrackBackground.TextureLeft = 0;
        this.TrackBackground.TextureTop = 48;
        this.TrackBackground.TextureWidth = 24;
        this.TrackBackground.Width = 0f;
        this.TrackBackground.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.TrackBackground.X = 0f;
        this.TrackBackground.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TrackBackground.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.TrackBackground.Y = 0f;
        this.TrackBackground.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TrackBackground.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.ThumbInstance.Text = @"";
        this.ThumbInstance.Visual.Width = 0f;
        this.ThumbInstance.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.ThumbInstance.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.ThumbInstance.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.ThumbInstance.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.ThumbInstance.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

    }
    private bool _isGeneratedVisualBuilt;
    protected override void ReactToVisualChanged()
    {
        if (_isGeneratedVisualBuilt) base.ReactToVisualChanged();
    }
    private void ReactToGeneratedVisual()
    {
        _isGeneratedVisualBuilt = true;
        ReactToVisualChanged();
    }
    partial void CustomInitialize();
}
