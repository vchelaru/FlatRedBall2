//Code for Controls/ColorPickerStandard (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components.Controls;
[global::Gum.DataTypes.GumElement("Controls/ColorPickerStandard", FormsType = typeof(global::Gum.Forms.Controls.ColorPicker))]
partial class ColorPickerStandard : global::Gum.Forms.Controls.ColorPicker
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
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/ColorPickerStandard");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new ColorPickerStandard(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(ColorPickerStandard)] = template;
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(global::Gum.Forms.Controls.ColorPicker)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/ColorPickerStandard", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public ContainerRuntime SaturationValueContainer { get; protected set; }
    public SpriteRuntime SaturationValueDisplay { get; protected set; }
    public RectangleRuntime SaturationValueOutline { get; protected set; }
    public ContainerRuntime SaturationValueIndicator { get; protected set; }
    public RectangleRuntime SaturationValueIndicatorOuter { get; protected set; }
    public RectangleRuntime SaturationValueIndicatorInner { get; protected set; }
    public ContainerRuntime HueContainer { get; protected set; }
    public SpriteRuntime HueDisplay { get; protected set; }
    public RectangleRuntime HueOutline { get; protected set; }
    public ContainerRuntime HueIndicator { get; protected set; }
    public RectangleRuntime HueIndicatorOuter { get; protected set; }
    public RectangleRuntime HueIndicatorInner { get; protected set; }

    public ColorPickerStandard(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public ColorPickerStandard() : base(new ContainerRuntime())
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
            this.Visual.Height = 160f;
            this.Visual.Width = 184f;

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
        SaturationValueContainer = new global::Gum.GueDeriving.ContainerRuntime();
        SaturationValueContainer.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (SaturationValueContainer.ElementSave != null) SaturationValueContainer.AddStatesAndCategoriesRecursivelyToGue(SaturationValueContainer.ElementSave);
        if (SaturationValueContainer.ElementSave != null)
        {
            this.SaturationValueContainer.IsRenderTarget = false;
        }
        SaturationValueContainer.AfterFullCreation();
        SaturationValueContainer.Tag = this.Visual.ElementSave?.GetInstance("SaturationValueContainer");
        SaturationValueContainer.ElementGueContainingThis = this.Visual;
        SaturationValueContainer.Name = "SaturationValueContainer";
        SaturationValueDisplay = new global::Gum.GueDeriving.SpriteRuntime();
        SaturationValueDisplay.ElementSave = ObjectFinder.Self.GetStandardElement("Sprite");
        if (SaturationValueDisplay.ElementSave != null) SaturationValueDisplay.AddStatesAndCategoriesRecursivelyToGue(SaturationValueDisplay.ElementSave);
        if (SaturationValueDisplay.ElementSave != null)
        {
            this.SaturationValueDisplay.Animate = false;
            this.SaturationValueDisplay.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.SaturationValueDisplay.SourceFileName = @"";
        }
        SaturationValueDisplay.AfterFullCreation();
        SaturationValueDisplay.Tag = this.Visual.ElementSave?.GetInstance("SaturationValueDisplay");
        SaturationValueDisplay.ElementGueContainingThis = this.Visual;
        SaturationValueDisplay.Name = "SaturationValueDisplay";
        SaturationValueOutline = new global::Gum.GueDeriving.RectangleRuntime();
        SaturationValueOutline.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (SaturationValueOutline.ElementSave != null) SaturationValueOutline.AddStatesAndCategoriesRecursivelyToGue(SaturationValueOutline.ElementSave);
        if (SaturationValueOutline.ElementSave != null)
        {
            if ((object)this.SaturationValueOutline is global::Gum.Wireframe.InteractiveGue SaturationValueOutlineInteractive) SaturationValueOutlineInteractive.ExposeChildrenEvents = false;
            this.SaturationValueOutline.Alpha2 = 255;
            this.SaturationValueOutline.Blue2 = 0;
            this.SaturationValueOutline.DropshadowOffsetY = 3f;
            this.SaturationValueOutline.GradientInnerRadius = 50f;
            this.SaturationValueOutline.GradientOuterRadius = 100f;
            this.SaturationValueOutline.GradientX2 = 100f;
            this.SaturationValueOutline.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.SaturationValueOutline.GradientY2 = 100f;
            this.SaturationValueOutline.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.SaturationValueOutline.Green2 = 255;
            this.SaturationValueOutline.Red2 = 255;
            this.SaturationValueOutline.StrokeWidth = 2f;
        }
        SaturationValueOutline.AfterFullCreation();
        SaturationValueOutline.Tag = this.Visual.ElementSave?.GetInstance("SaturationValueOutline");
        SaturationValueOutline.ElementGueContainingThis = this.Visual;
        SaturationValueOutline.Name = "SaturationValueOutline";
        SaturationValueIndicator = new global::Gum.GueDeriving.ContainerRuntime();
        SaturationValueIndicator.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (SaturationValueIndicator.ElementSave != null) SaturationValueIndicator.AddStatesAndCategoriesRecursivelyToGue(SaturationValueIndicator.ElementSave);
        if (SaturationValueIndicator.ElementSave != null)
        {
            this.SaturationValueIndicator.IsRenderTarget = false;
        }
        SaturationValueIndicator.AfterFullCreation();
        SaturationValueIndicator.Tag = this.Visual.ElementSave?.GetInstance("SaturationValueIndicator");
        SaturationValueIndicator.ElementGueContainingThis = this.Visual;
        SaturationValueIndicator.Name = "SaturationValueIndicator";
        SaturationValueIndicatorOuter = new global::Gum.GueDeriving.RectangleRuntime();
        SaturationValueIndicatorOuter.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (SaturationValueIndicatorOuter.ElementSave != null) SaturationValueIndicatorOuter.AddStatesAndCategoriesRecursivelyToGue(SaturationValueIndicatorOuter.ElementSave);
        if (SaturationValueIndicatorOuter.ElementSave != null)
        {
            if ((object)this.SaturationValueIndicatorOuter is global::Gum.Wireframe.InteractiveGue SaturationValueIndicatorOuterInteractive) SaturationValueIndicatorOuterInteractive.ExposeChildrenEvents = false;
            this.SaturationValueIndicatorOuter.Alpha2 = 255;
            this.SaturationValueIndicatorOuter.Blue2 = 0;
            this.SaturationValueIndicatorOuter.DropshadowOffsetY = 3f;
            this.SaturationValueIndicatorOuter.GradientInnerRadius = 50f;
            this.SaturationValueIndicatorOuter.GradientOuterRadius = 100f;
            this.SaturationValueIndicatorOuter.GradientX2 = 100f;
            this.SaturationValueIndicatorOuter.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.SaturationValueIndicatorOuter.GradientY2 = 100f;
            this.SaturationValueIndicatorOuter.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.SaturationValueIndicatorOuter.Green2 = 255;
            this.SaturationValueIndicatorOuter.Red2 = 255;
            this.SaturationValueIndicatorOuter.StrokeWidth = 2f;
        }
        SaturationValueIndicatorOuter.AfterFullCreation();
        SaturationValueIndicatorOuter.Tag = this.Visual.ElementSave?.GetInstance("SaturationValueIndicatorOuter");
        SaturationValueIndicatorOuter.ElementGueContainingThis = this.Visual;
        SaturationValueIndicatorOuter.Name = "SaturationValueIndicatorOuter";
        SaturationValueIndicatorInner = new global::Gum.GueDeriving.RectangleRuntime();
        SaturationValueIndicatorInner.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (SaturationValueIndicatorInner.ElementSave != null) SaturationValueIndicatorInner.AddStatesAndCategoriesRecursivelyToGue(SaturationValueIndicatorInner.ElementSave);
        if (SaturationValueIndicatorInner.ElementSave != null)
        {
            if ((object)this.SaturationValueIndicatorInner is global::Gum.Wireframe.InteractiveGue SaturationValueIndicatorInnerInteractive) SaturationValueIndicatorInnerInteractive.ExposeChildrenEvents = false;
            this.SaturationValueIndicatorInner.Alpha2 = 255;
            this.SaturationValueIndicatorInner.Blue2 = 0;
            this.SaturationValueIndicatorInner.DropshadowOffsetY = 3f;
            this.SaturationValueIndicatorInner.GradientInnerRadius = 50f;
            this.SaturationValueIndicatorInner.GradientOuterRadius = 100f;
            this.SaturationValueIndicatorInner.GradientX2 = 100f;
            this.SaturationValueIndicatorInner.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.SaturationValueIndicatorInner.GradientY2 = 100f;
            this.SaturationValueIndicatorInner.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.SaturationValueIndicatorInner.Green2 = 255;
            this.SaturationValueIndicatorInner.Red2 = 255;
            this.SaturationValueIndicatorInner.StrokeWidth = 2f;
        }
        SaturationValueIndicatorInner.AfterFullCreation();
        SaturationValueIndicatorInner.Tag = this.Visual.ElementSave?.GetInstance("SaturationValueIndicatorInner");
        SaturationValueIndicatorInner.ElementGueContainingThis = this.Visual;
        SaturationValueIndicatorInner.Name = "SaturationValueIndicatorInner";
        HueContainer = new global::Gum.GueDeriving.ContainerRuntime();
        HueContainer.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (HueContainer.ElementSave != null) HueContainer.AddStatesAndCategoriesRecursivelyToGue(HueContainer.ElementSave);
        if (HueContainer.ElementSave != null)
        {
            this.HueContainer.IsRenderTarget = false;
        }
        HueContainer.AfterFullCreation();
        HueContainer.Tag = this.Visual.ElementSave?.GetInstance("HueContainer");
        HueContainer.ElementGueContainingThis = this.Visual;
        HueContainer.Name = "HueContainer";
        HueDisplay = new global::Gum.GueDeriving.SpriteRuntime();
        HueDisplay.ElementSave = ObjectFinder.Self.GetStandardElement("Sprite");
        if (HueDisplay.ElementSave != null) HueDisplay.AddStatesAndCategoriesRecursivelyToGue(HueDisplay.ElementSave);
        if (HueDisplay.ElementSave != null)
        {
            this.HueDisplay.Animate = false;
            this.HueDisplay.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.HueDisplay.SourceFileName = @"";
        }
        HueDisplay.AfterFullCreation();
        HueDisplay.Tag = this.Visual.ElementSave?.GetInstance("HueDisplay");
        HueDisplay.ElementGueContainingThis = this.Visual;
        HueDisplay.Name = "HueDisplay";
        HueOutline = new global::Gum.GueDeriving.RectangleRuntime();
        HueOutline.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (HueOutline.ElementSave != null) HueOutline.AddStatesAndCategoriesRecursivelyToGue(HueOutline.ElementSave);
        if (HueOutline.ElementSave != null)
        {
            if ((object)this.HueOutline is global::Gum.Wireframe.InteractiveGue HueOutlineInteractive) HueOutlineInteractive.ExposeChildrenEvents = false;
            this.HueOutline.Alpha2 = 255;
            this.HueOutline.Blue2 = 0;
            this.HueOutline.DropshadowOffsetY = 3f;
            this.HueOutline.GradientInnerRadius = 50f;
            this.HueOutline.GradientOuterRadius = 100f;
            this.HueOutline.GradientX2 = 100f;
            this.HueOutline.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HueOutline.GradientY2 = 100f;
            this.HueOutline.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HueOutline.Green2 = 255;
            this.HueOutline.Red2 = 255;
            this.HueOutline.StrokeWidth = 2f;
        }
        HueOutline.AfterFullCreation();
        HueOutline.Tag = this.Visual.ElementSave?.GetInstance("HueOutline");
        HueOutline.ElementGueContainingThis = this.Visual;
        HueOutline.Name = "HueOutline";
        HueIndicator = new global::Gum.GueDeriving.ContainerRuntime();
        HueIndicator.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (HueIndicator.ElementSave != null) HueIndicator.AddStatesAndCategoriesRecursivelyToGue(HueIndicator.ElementSave);
        if (HueIndicator.ElementSave != null)
        {
            this.HueIndicator.IsRenderTarget = false;
        }
        HueIndicator.AfterFullCreation();
        HueIndicator.Tag = this.Visual.ElementSave?.GetInstance("HueIndicator");
        HueIndicator.ElementGueContainingThis = this.Visual;
        HueIndicator.Name = "HueIndicator";
        HueIndicatorOuter = new global::Gum.GueDeriving.RectangleRuntime();
        HueIndicatorOuter.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (HueIndicatorOuter.ElementSave != null) HueIndicatorOuter.AddStatesAndCategoriesRecursivelyToGue(HueIndicatorOuter.ElementSave);
        if (HueIndicatorOuter.ElementSave != null)
        {
            if ((object)this.HueIndicatorOuter is global::Gum.Wireframe.InteractiveGue HueIndicatorOuterInteractive) HueIndicatorOuterInteractive.ExposeChildrenEvents = false;
            this.HueIndicatorOuter.Alpha2 = 255;
            this.HueIndicatorOuter.Blue2 = 0;
            this.HueIndicatorOuter.DropshadowOffsetY = 3f;
            this.HueIndicatorOuter.GradientInnerRadius = 50f;
            this.HueIndicatorOuter.GradientOuterRadius = 100f;
            this.HueIndicatorOuter.GradientX2 = 100f;
            this.HueIndicatorOuter.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HueIndicatorOuter.GradientY2 = 100f;
            this.HueIndicatorOuter.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HueIndicatorOuter.Green2 = 255;
            this.HueIndicatorOuter.Red2 = 255;
            this.HueIndicatorOuter.StrokeWidth = 2f;
        }
        HueIndicatorOuter.AfterFullCreation();
        HueIndicatorOuter.Tag = this.Visual.ElementSave?.GetInstance("HueIndicatorOuter");
        HueIndicatorOuter.ElementGueContainingThis = this.Visual;
        HueIndicatorOuter.Name = "HueIndicatorOuter";
        HueIndicatorInner = new global::Gum.GueDeriving.RectangleRuntime();
        HueIndicatorInner.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (HueIndicatorInner.ElementSave != null) HueIndicatorInner.AddStatesAndCategoriesRecursivelyToGue(HueIndicatorInner.ElementSave);
        if (HueIndicatorInner.ElementSave != null)
        {
            if ((object)this.HueIndicatorInner is global::Gum.Wireframe.InteractiveGue HueIndicatorInnerInteractive) HueIndicatorInnerInteractive.ExposeChildrenEvents = false;
            this.HueIndicatorInner.Alpha2 = 255;
            this.HueIndicatorInner.Blue2 = 0;
            this.HueIndicatorInner.DropshadowOffsetY = 3f;
            this.HueIndicatorInner.GradientInnerRadius = 50f;
            this.HueIndicatorInner.GradientOuterRadius = 100f;
            this.HueIndicatorInner.GradientX2 = 100f;
            this.HueIndicatorInner.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HueIndicatorInner.GradientY2 = 100f;
            this.HueIndicatorInner.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.HueIndicatorInner.Green2 = 255;
            this.HueIndicatorInner.Red2 = 255;
            this.HueIndicatorInner.StrokeWidth = 2f;
        }
        HueIndicatorInner.AfterFullCreation();
        HueIndicatorInner.Tag = this.Visual.ElementSave?.GetInstance("HueIndicatorInner");
        HueIndicatorInner.ElementGueContainingThis = this.Visual;
        HueIndicatorInner.Name = "HueIndicatorInner";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        SaturationValueContainer = this.Visual?.GetGraphicalUiElementByName("SaturationValueContainer") as global::Gum.GueDeriving.ContainerRuntime;
        SaturationValueDisplay = this.Visual?.GetGraphicalUiElementByName("SaturationValueDisplay") as global::Gum.GueDeriving.SpriteRuntime;
        SaturationValueOutline = this.Visual?.GetGraphicalUiElementByName("SaturationValueOutline") as global::Gum.GueDeriving.RectangleRuntime;
        SaturationValueIndicator = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicator") as global::Gum.GueDeriving.ContainerRuntime;
        SaturationValueIndicatorOuter = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicatorOuter") as global::Gum.GueDeriving.RectangleRuntime;
        SaturationValueIndicatorInner = this.Visual?.GetGraphicalUiElementByName("SaturationValueIndicatorInner") as global::Gum.GueDeriving.RectangleRuntime;
        HueContainer = this.Visual?.GetGraphicalUiElementByName("HueContainer") as global::Gum.GueDeriving.ContainerRuntime;
        HueDisplay = this.Visual?.GetGraphicalUiElementByName("HueDisplay") as global::Gum.GueDeriving.SpriteRuntime;
        HueOutline = this.Visual?.GetGraphicalUiElementByName("HueOutline") as global::Gum.GueDeriving.RectangleRuntime;
        HueIndicator = this.Visual?.GetGraphicalUiElementByName("HueIndicator") as global::Gum.GueDeriving.ContainerRuntime;
        HueIndicatorOuter = this.Visual?.GetGraphicalUiElementByName("HueIndicatorOuter") as global::Gum.GueDeriving.RectangleRuntime;
        HueIndicatorInner = this.Visual?.GetGraphicalUiElementByName("HueIndicatorInner") as global::Gum.GueDeriving.RectangleRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/ColorPickerStandard");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.SaturationValueContainer);
        SaturationValueContainer.AddChild(SaturationValueDisplay);
        SaturationValueContainer.AddChild(SaturationValueOutline);
        SaturationValueContainer.AddChild(SaturationValueIndicator);
        SaturationValueIndicator.AddChild(SaturationValueIndicatorOuter);
        SaturationValueIndicator.AddChild(SaturationValueIndicatorInner);
        this.Visual.AddChild(this.HueContainer);
        HueContainer.AddChild(HueDisplay);
        HueContainer.AddChild(HueOutline);
        HueContainer.AddChild(HueIndicator);
        HueIndicator.AddChild(HueIndicatorOuter);
        HueIndicator.AddChild(HueIndicatorInner);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.SaturationValueContainer.ClipsChildren = true;
        this.SaturationValueContainer.Height = 0f;
        this.SaturationValueContainer.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.SaturationValueContainer.Width = -24f;
        this.SaturationValueContainer.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.SaturationValueDisplay.Height = 0f;
        this.SaturationValueDisplay.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.SaturationValueDisplay.Width = 0f;
        this.SaturationValueDisplay.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.SaturationValueOutline.Height = 0f;
        this.SaturationValueOutline.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.SaturationValueOutline.StrokeBlue = 80;
        this.SaturationValueOutline.StrokeGreen = 80;
        this.SaturationValueOutline.StrokeRed = 80;
        this.SaturationValueOutline.Width = 0f;
        this.SaturationValueOutline.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.SaturationValueIndicator.Height = 11f;
        this.SaturationValueIndicator.Width = 11f;
        this.SaturationValueIndicator.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.SaturationValueIndicator.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;

        this.SaturationValueIndicatorOuter.Height = 0f;
        this.SaturationValueIndicatorOuter.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.SaturationValueIndicatorOuter.StrokeBlue = 0;
        this.SaturationValueIndicatorOuter.StrokeGreen = 0;
        this.SaturationValueIndicatorOuter.StrokeRed = 0;
        this.SaturationValueIndicatorOuter.Width = 0f;
        this.SaturationValueIndicatorOuter.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.SaturationValueIndicatorInner.Height = -2f;
        this.SaturationValueIndicatorInner.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.SaturationValueIndicatorInner.Width = -2f;
        this.SaturationValueIndicatorInner.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.SaturationValueIndicatorInner.X = 1f;
        this.SaturationValueIndicatorInner.Y = 1f;

        this.HueContainer.ClipsChildren = true;
        this.HueContainer.Height = 0f;
        this.HueContainer.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HueContainer.Width = 20f;
        this.HueContainer.X = 0f;
        this.HueContainer.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.HueContainer.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;

        this.HueDisplay.Height = 0f;
        this.HueDisplay.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HueDisplay.Width = 0f;
        this.HueDisplay.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.HueOutline.Height = 0f;
        this.HueOutline.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HueOutline.StrokeBlue = 80;
        this.HueOutline.StrokeGreen = 80;
        this.HueOutline.StrokeRed = 80;
        this.HueOutline.Width = 0f;
        this.HueOutline.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.HueIndicator.Height = 5f;
        this.HueIndicator.Width = 20f;
        this.HueIndicator.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;

        this.HueIndicatorOuter.Height = 0f;
        this.HueIndicatorOuter.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HueIndicatorOuter.StrokeBlue = 0;
        this.HueIndicatorOuter.StrokeGreen = 0;
        this.HueIndicatorOuter.StrokeRed = 0;
        this.HueIndicatorOuter.Width = 0f;
        this.HueIndicatorOuter.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.HueIndicatorInner.Height = -2f;
        this.HueIndicatorInner.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HueIndicatorInner.Width = -2f;
        this.HueIndicatorInner.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.HueIndicatorInner.X = 1f;
        this.HueIndicatorInner.Y = 1f;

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
