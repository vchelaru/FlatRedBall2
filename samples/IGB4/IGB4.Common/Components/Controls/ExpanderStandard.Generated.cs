//Code for Controls/ExpanderStandard (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components.Elements;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ExpanderStandard", FormsType = typeof(global::Gum.Forms.Controls.Expander))]
partial class ExpanderStandard : global::Gum.Forms.Controls.Expander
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ExpanderStandard");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ExpanderStandard(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ExpanderStandard)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.Expander)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ExpanderStandard", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public enum ExpanderCategory
    {
        Collapsed,
        Expanded,
        DisabledCollapsed,
        DisabledExpanded,
    }

    private ExpanderCategory? _expanderCategoryState;
    public ExpanderCategory? ExpanderCategoryState
    {
        get => _expanderCategoryState;
        set
        {
            _expanderCategoryState = value;
            var appliedDynamically = false;
            if(!appliedDynamically)
            {
                switch (value)
                {
                    case ExpanderCategory.Collapsed:
                        this.ArrowIndicator.Visual.Rotation = 0f;
                        this.ContentContainer.Visible = false;
                        break;
                    case ExpanderCategory.Expanded:
                        this.ArrowIndicator.Visual.Rotation = 90f;
                        this.ContentContainer.Visible = true;
                        break;
                    case ExpanderCategory.DisabledCollapsed:
                        this.ArrowIndicator.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.Gray;
                        this.ArrowIndicator.Visual.Rotation = 0f;
                        this.ContentContainer.Visible = false;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                    case ExpanderCategory.DisabledExpanded:
                        this.ArrowIndicator.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.Gray;
                        this.ArrowIndicator.Visual.Rotation = 90f;
                        this.ContentContainer.Visible = true;
                        this.TextInstance.Blue = 130;
                        this.TextInstance.Green = 130;
                        this.TextInstance.Red = 130;
                        break;
                }
            }
        }
    }
    public ContainerRuntime HeaderContainer { get; protected set; }
    public RectangleRuntime HeaderBackground { get; protected set; }
    public Icon ArrowIndicator { get; protected set; }
    public TextRuntime TextInstance { get; protected set; }
    public ContainerRuntime ContentContainer { get; protected set; }


    public ExpanderStandard(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ExpanderStandard() : base(new ContainerRuntime())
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
            this.Visual.ChildrenLayout = global::Gum.Managers.ChildrenLayout.TopToBottomStack;
            this.Visual.Height = 0f;
            this.Visual.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
            this.Visual.Width = 0f;
            this.Visual.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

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
        HeaderContainer = new global::Gum.GueDeriving.ContainerRuntime();
        HeaderContainer.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (HeaderContainer.ElementSave != null) HeaderContainer.AddStatesAndCategoriesRecursivelyToGue(HeaderContainer.ElementSave);
        if (HeaderContainer.ElementSave != null)
        {
            this.HeaderContainer.IsRenderTarget = false;
        }
        HeaderContainer.AfterFullCreation();
        HeaderContainer.Tag = this.Visual.ElementSave?.GetInstance("HeaderContainer");
        HeaderContainer.ElementGueContainingThis = this.Visual;
        HeaderContainer.Name = "HeaderContainer";
        HeaderBackground = new global::Gum.GueDeriving.RectangleRuntime();
        HeaderBackground.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (HeaderBackground.ElementSave != null) HeaderBackground.AddStatesAndCategoriesRecursivelyToGue(HeaderBackground.ElementSave);
        if (HeaderBackground.ElementSave != null)
        {
            if ((object)this.HeaderBackground is global::Gum.Wireframe.InteractiveGue HeaderBackgroundInteractive) HeaderBackgroundInteractive.ExposeChildrenEvents = false;
            this.HeaderBackground.Alpha2 = 255;
            this.HeaderBackground.Blue2 = 0;
            this.HeaderBackground.DropshadowOffsetY = 3f;
            this.HeaderBackground.GradientInnerRadius = 50f;
            this.HeaderBackground.GradientOuterRadius = 100f;
            this.HeaderBackground.GradientX2 = 100f;
            this.HeaderBackground.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HeaderBackground.GradientY2 = 100f;
            this.HeaderBackground.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HeaderBackground.Green2 = 255;
            this.HeaderBackground.Red2 = 255;
            this.HeaderBackground.StrokeWidth = 2f;
        }
        HeaderBackground.AfterFullCreation();
        HeaderBackground.Tag = this.Visual.ElementSave?.GetInstance("HeaderBackground");
        HeaderBackground.ElementGueContainingThis = this.Visual;
        HeaderBackground.Name = "HeaderBackground";
        ArrowIndicator = new IGB4.Components.Elements.Icon();
        ArrowIndicator.Visual.Tag = this.Visual.ElementSave?.GetInstance("ArrowIndicator");
        ArrowIndicator.Visual.ElementGueContainingThis = this.Visual;
        ArrowIndicator.Name = "ArrowIndicator";
        TextInstance = new global::Gum.GueDeriving.TextRuntime();
        TextInstance.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TextInstance.ElementSave != null) TextInstance.AddStatesAndCategoriesRecursivelyToGue(TextInstance.ElementSave);
        if (TextInstance.ElementSave != null)
        {
            this.TextInstance.ExposeChildrenEvents = false;
            this.TextInstance.CustomFontFile = @"";
            this.TextInstance.DropshadowAlpha = 255;
            this.TextInstance.DropshadowBlue = 0;
            this.TextInstance.DropshadowBlur = 3f;
            this.TextInstance.DropshadowGreen = 0;
            this.TextInstance.DropshadowOffsetX = 0f;
            this.TextInstance.DropshadowOffsetY = 3f;
            this.TextInstance.DropshadowRed = 0;
            this.TextInstance.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TextInstance.FontScale = 1f;
            this.TextInstance.FontSize = 18;
            this.TextInstance.HasDropshadow = false;
            this.TextInstance.Height = 50f;
            this.TextInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TextInstance.IsBold = false;
            this.TextInstance.IsItalic = false;
            this.TextInstance.LineHeightMultiplier = 1f;
            this.TextInstance.OutlineThickness = 0;
            this.TextInstance.Text = @"Hello";
            this.TextInstance.UseCustomFont = false;
            this.TextInstance.UseFontSmoothing = true;
            this.TextInstance.Width = 100f;
            this.TextInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TextInstance.AfterFullCreation();
        TextInstance.Tag = this.Visual.ElementSave?.GetInstance("TextInstance");
        TextInstance.ElementGueContainingThis = this.Visual;
        TextInstance.Name = "TextInstance";
        ContentContainer = new global::Gum.GueDeriving.ContainerRuntime();
        ContentContainer.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (ContentContainer.ElementSave != null) ContentContainer.AddStatesAndCategoriesRecursivelyToGue(ContentContainer.ElementSave);
        if (ContentContainer.ElementSave != null)
        {
            this.ContentContainer.IsRenderTarget = false;
        }
        ContentContainer.AfterFullCreation();
        ContentContainer.Tag = this.Visual.ElementSave?.GetInstance("ContentContainer");
        ContentContainer.ElementGueContainingThis = this.Visual;
        ContentContainer.Name = "ContentContainer";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        HeaderContainer = this.Visual?.GetGraphicalUiElementByName("HeaderContainer") as global::Gum.GueDeriving.ContainerRuntime;
        HeaderBackground = this.Visual?.GetGraphicalUiElementByName("HeaderBackground") as global::Gum.GueDeriving.RectangleRuntime;
        ArrowIndicator = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<Icon>(this.Visual,"ArrowIndicator");
        TextInstance = this.Visual?.GetGraphicalUiElementByName("TextInstance") as global::Gum.GueDeriving.TextRuntime;
        ContentContainer = this.Visual?.GetGraphicalUiElementByName("ContentContainer") as global::Gum.GueDeriving.ContainerRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/ExpanderStandard");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.HeaderContainer);
        HeaderContainer.AddChild(HeaderBackground);
        HeaderContainer.AddChild(ArrowIndicator.Visual);
        HeaderContainer.AddChild(TextInstance);
        this.Visual.AddChild(this.ContentContainer);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.HeaderContainer.Height = 32f;
        this.HeaderContainer.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.HeaderContainer.Width = 0f;
        this.HeaderContainer.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.HeaderBackground.FillBlue = 211;
        this.HeaderBackground.FillGreen = 211;
        this.HeaderBackground.FillRed = 211;
        this.HeaderBackground.Height = 0f;
        this.HeaderBackground.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HeaderBackground.IsFilled = true;
        this.HeaderBackground.StrokeWidth = 0f;
        this.HeaderBackground.Width = 0f;
        this.HeaderBackground.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HeaderBackground.X = 0f;
        this.HeaderBackground.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.HeaderBackground.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.HeaderBackground.Y = 0f;
        this.HeaderBackground.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.HeaderBackground.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.ArrowIndicator.ColorCategoryState = IGB4.Components.Elements.Icon.ColorCategory.DarkGray;
        this.ArrowIndicator.IconCategoryState = IGB4.Components.Elements.Icon.IconCategory.Arrow2;
        this.ArrowIndicator.Visual.Rotation = 0f;
        this.ArrowIndicator.Visual.X = 4f;
        this.ArrowIndicator.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.ArrowIndicator.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
        this.ArrowIndicator.Visual.Y = 0f;
        this.ArrowIndicator.Visual.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.ArrowIndicator.Visual.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.TextInstance.Blue = 80;
        this.TextInstance.Font = @"Fonts/LiberationSans-Regular.ttf";
        this.TextInstance.FontSize = 14;
        this.TextInstance.Green = 70;
        this.TextInstance.Height = 0f;
        this.TextInstance.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        ((TextRuntime)this.TextInstance).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.TextInstance.Red = 70;
        this.TextInstance.Text = @"Expander";
        ((TextRuntime)this.TextInstance).VerticalAlignment = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TextInstance.Width = -48f;
        this.TextInstance.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.TextInstance.X = 40f;
        this.TextInstance.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Left;
        this.TextInstance.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
        this.TextInstance.Y = 0f;
        this.TextInstance.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TextInstance.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.ContentContainer.Height = 0f;
        this.ContentContainer.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ContentContainer.Visible = false;
        this.ContentContainer.Width = 0f;
        this.ContentContainer.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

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
