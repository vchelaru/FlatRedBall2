//Code for PauseGum (Container)
using Gum;
using Gum.Converters;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using GumRuntime;
using IGB4.Components;
using RenderingLibrary.Graphics;
using System.Linq;
namespace IGB4.Components;
[global::Gum.DataTypes.GumElement("PauseGum")]
partial class PauseGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("PauseGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new PauseGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(PauseGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("PauseGum", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }
    public RectangleRuntime Dim { get; protected set; }
    public ContainerRuntime Panel { get; protected set; }
    public RectangleRuntime PanelBackground { get; protected set; }
    public ContainerRuntime Content { get; protected set; }
    public TextRuntime TitleText { get; protected set; }
    public PillButtonGum ResumeButton { get; protected set; }
    public PillButtonGum RestartButton { get; protected set; }
    public SpriteRuntime QrCode { get; protected set; }
    public TextRuntime QrCaption { get; protected set; }

    public PauseGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public PauseGum() : base(new ContainerRuntime())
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
        Dim = new global::Gum.GueDeriving.RectangleRuntime();
        Dim.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (Dim.ElementSave != null) Dim.AddStatesAndCategoriesRecursivelyToGue(Dim.ElementSave);
        if (Dim.ElementSave != null)
        {
            if ((object)this.Dim is global::Gum.Wireframe.InteractiveGue DimInteractive) DimInteractive.ExposeChildrenEvents = false;
            this.Dim.Alpha2 = 255;
            this.Dim.Blue2 = 0;
            this.Dim.DropshadowOffsetY = 3f;
            this.Dim.GradientInnerRadius = 50f;
            this.Dim.GradientOuterRadius = 100f;
            this.Dim.GradientX2 = 100f;
            this.Dim.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Dim.GradientY2 = 100f;
            this.Dim.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.Dim.Green2 = 255;
            this.Dim.Red2 = 255;
            this.Dim.StrokeWidth = 2f;
        }
        Dim.AfterFullCreation();
        Dim.Tag = this.Visual.ElementSave?.GetInstance("Dim");
        Dim.ElementGueContainingThis = this.Visual;
        Dim.Name = "Dim";
        Panel = new global::Gum.GueDeriving.ContainerRuntime();
        Panel.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (Panel.ElementSave != null) Panel.AddStatesAndCategoriesRecursivelyToGue(Panel.ElementSave);
        if (Panel.ElementSave != null)
        {
            this.Panel.IsRenderTarget = false;
        }
        Panel.AfterFullCreation();
        Panel.Tag = this.Visual.ElementSave?.GetInstance("Panel");
        Panel.ElementGueContainingThis = this.Visual;
        Panel.Name = "Panel";
        PanelBackground = new global::Gum.GueDeriving.RectangleRuntime();
        PanelBackground.ElementSave = ObjectFinder.Self.GetStandardElement("Rectangle");
        if (PanelBackground.ElementSave != null) PanelBackground.AddStatesAndCategoriesRecursivelyToGue(PanelBackground.ElementSave);
        if (PanelBackground.ElementSave != null)
        {
            if ((object)this.PanelBackground is global::Gum.Wireframe.InteractiveGue PanelBackgroundInteractive) PanelBackgroundInteractive.ExposeChildrenEvents = false;
            this.PanelBackground.Alpha2 = 255;
            this.PanelBackground.Blue2 = 0;
            this.PanelBackground.DropshadowOffsetY = 3f;
            this.PanelBackground.GradientInnerRadius = 50f;
            this.PanelBackground.GradientOuterRadius = 100f;
            this.PanelBackground.GradientX2 = 100f;
            this.PanelBackground.GradientY1Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.PanelBackground.GradientY2 = 100f;
            this.PanelBackground.GradientY2Units = global::Gum.Converters.GeneralUnitType.PixelsFromSmall;
            this.PanelBackground.Green2 = 255;
            this.PanelBackground.Red2 = 255;
            this.PanelBackground.StrokeWidth = 2f;
        }
        PanelBackground.AfterFullCreation();
        PanelBackground.Tag = this.Visual.ElementSave?.GetInstance("PanelBackground");
        PanelBackground.ElementGueContainingThis = this.Visual;
        PanelBackground.Name = "PanelBackground";
        Content = new global::Gum.GueDeriving.ContainerRuntime();
        Content.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (Content.ElementSave != null) Content.AddStatesAndCategoriesRecursivelyToGue(Content.ElementSave);
        if (Content.ElementSave != null)
        {
            this.Content.IsRenderTarget = false;
        }
        Content.AfterFullCreation();
        Content.Tag = this.Visual.ElementSave?.GetInstance("Content");
        Content.ElementGueContainingThis = this.Visual;
        Content.Name = "Content";
        TitleText = new global::Gum.GueDeriving.TextRuntime();
        TitleText.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TitleText.ElementSave != null) TitleText.AddStatesAndCategoriesRecursivelyToGue(TitleText.ElementSave);
        if (TitleText.ElementSave != null)
        {
            this.TitleText.ExposeChildrenEvents = false;
            this.TitleText.CustomFontFile = @"";
            this.TitleText.DropshadowAlpha = 255;
            this.TitleText.DropshadowBlue = 0;
            this.TitleText.DropshadowBlur = 3f;
            this.TitleText.DropshadowGreen = 0;
            this.TitleText.DropshadowOffsetX = 0f;
            this.TitleText.DropshadowOffsetY = 3f;
            this.TitleText.DropshadowRed = 0;
            this.TitleText.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TitleText.FontScale = 1f;
            this.TitleText.FontSize = 18;
            this.TitleText.HasDropshadow = false;
            this.TitleText.Height = 50f;
            this.TitleText.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TitleText.IsBold = false;
            this.TitleText.IsItalic = false;
            this.TitleText.LineHeightMultiplier = 1f;
            this.TitleText.OutlineThickness = 0;
            this.TitleText.Text = @"Hello";
            this.TitleText.UseCustomFont = false;
            this.TitleText.UseFontSmoothing = true;
            this.TitleText.Width = 100f;
            this.TitleText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TitleText.AfterFullCreation();
        TitleText.Tag = this.Visual.ElementSave?.GetInstance("TitleText");
        TitleText.ElementGueContainingThis = this.Visual;
        TitleText.Name = "TitleText";
        ResumeButton = new IGB4.Components.PillButtonGum();
        ResumeButton.Visual.Tag = this.Visual.ElementSave?.GetInstance("ResumeButton");
        ResumeButton.Visual.ElementGueContainingThis = this.Visual;
        ResumeButton.Name = "ResumeButton";
        RestartButton = new IGB4.Components.PillButtonGum();
        RestartButton.Visual.Tag = this.Visual.ElementSave?.GetInstance("RestartButton");
        RestartButton.Visual.ElementGueContainingThis = this.Visual;
        RestartButton.Name = "RestartButton";
        QrCode = new global::Gum.GueDeriving.SpriteRuntime();
        QrCode.ElementSave = ObjectFinder.Self.GetStandardElement("Sprite");
        if (QrCode.ElementSave != null) QrCode.AddStatesAndCategoriesRecursivelyToGue(QrCode.ElementSave);
        if (QrCode.ElementSave != null)
        {
            this.QrCode.Animate = false;
            this.QrCode.Blend = global::Gum.RenderingLibrary.Blend.Normal;
            this.QrCode.SourceFileName = @"";
        }
        QrCode.AfterFullCreation();
        QrCode.Tag = this.Visual.ElementSave?.GetInstance("QrCode");
        QrCode.ElementGueContainingThis = this.Visual;
        QrCode.Name = "QrCode";
        QrCaption = new global::Gum.GueDeriving.TextRuntime();
        QrCaption.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (QrCaption.ElementSave != null) QrCaption.AddStatesAndCategoriesRecursivelyToGue(QrCaption.ElementSave);
        if (QrCaption.ElementSave != null)
        {
            this.QrCaption.ExposeChildrenEvents = false;
            this.QrCaption.CustomFontFile = @"";
            this.QrCaption.DropshadowAlpha = 255;
            this.QrCaption.DropshadowBlue = 0;
            this.QrCaption.DropshadowBlur = 3f;
            this.QrCaption.DropshadowGreen = 0;
            this.QrCaption.DropshadowOffsetX = 0f;
            this.QrCaption.DropshadowOffsetY = 3f;
            this.QrCaption.DropshadowRed = 0;
            this.QrCaption.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.QrCaption.FontScale = 1f;
            this.QrCaption.FontSize = 18;
            this.QrCaption.HasDropshadow = false;
            this.QrCaption.Height = 50f;
            this.QrCaption.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.QrCaption.IsBold = false;
            this.QrCaption.IsItalic = false;
            this.QrCaption.LineHeightMultiplier = 1f;
            this.QrCaption.OutlineThickness = 0;
            this.QrCaption.Text = @"Hello";
            this.QrCaption.UseCustomFont = false;
            this.QrCaption.UseFontSmoothing = true;
            this.QrCaption.Width = 100f;
            this.QrCaption.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        QrCaption.AfterFullCreation();
        QrCaption.Tag = this.Visual.ElementSave?.GetInstance("QrCaption");
        QrCaption.ElementGueContainingThis = this.Visual;
        QrCaption.Name = "QrCaption";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Dim = this.Visual?.GetGraphicalUiElementByName("Dim") as global::Gum.GueDeriving.RectangleRuntime;
        Panel = this.Visual?.GetGraphicalUiElementByName("Panel") as global::Gum.GueDeriving.ContainerRuntime;
        PanelBackground = this.Visual?.GetGraphicalUiElementByName("PanelBackground") as global::Gum.GueDeriving.RectangleRuntime;
        Content = this.Visual?.GetGraphicalUiElementByName("Content") as global::Gum.GueDeriving.ContainerRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        ResumeButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"ResumeButton");
        RestartButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"RestartButton");
        QrCode = this.Visual?.GetGraphicalUiElementByName("QrCode") as global::Gum.GueDeriving.SpriteRuntime;
        QrCaption = this.Visual?.GetGraphicalUiElementByName("QrCaption") as global::Gum.GueDeriving.TextRuntime;
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("PauseGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Dim);
        this.Visual.AddChild(this.Panel);
        Panel.AddChild(PanelBackground);
        Panel.AddChild(Content);
        Content.AddChild(TitleText);
        Content.AddChild(ResumeButton.Visual);
        Content.AddChild(RestartButton.Visual);
        Content.AddChild(QrCode);
        Content.AddChild(QrCaption);
    }
    protected virtual void ApplyDefaultVariables()
    {
        this.Dim.FillAlpha = 153;
        this.Dim.FillBlue = 24;
        this.Dim.FillGreen = 10;
        this.Dim.FillRed = 8;
        this.Dim.Height = 0f;
        this.Dim.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Dim.IsFilled = true;
        this.Dim.StrokeWidth = 0f;
        this.Dim.Width = 0f;
        this.Dim.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.Panel.Height = 0f;
        this.Panel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.Panel.Width = 300f;
        this.Panel.X = 0f;
        this.Panel.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Panel.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Panel.Y = 0f;
        this.Panel.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.Panel.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.PanelBackground.CornerRadius = 22f;
        this.PanelBackground.FillBlue = 92;
        this.PanelBackground.FillGreen = 46;
        this.PanelBackground.FillRed = 58;
        this.PanelBackground.Height = 0f;
        this.PanelBackground.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.PanelBackground.IgnoredByParentSize = true;
        this.PanelBackground.IsFilled = true;
        this.PanelBackground.StrokeWidth = 0f;
        this.PanelBackground.Width = 0f;
        this.PanelBackground.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.Content.ChildrenLayout = global::Gum.Managers.ChildrenLayout.TopToBottomStack;
        this.Content.Height = 28f;
        this.Content.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.Content.StackSpacing = 14f;
        this.Content.Width = -56f;
        this.Content.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;
        this.Content.X = 0f;
        this.Content.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.Content.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;
        this.Content.Y = 28f;

        this.TitleText.Blue = 232;
        this.TitleText.FontSize = 36;
        this.TitleText.Green = 239;
        ((TextRuntime)this.TitleText).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TitleText.Red = 241;
        this.TitleText.Text = @"Paused";
        this.TitleText.Width = 0f;
        this.TitleText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.ResumeButton.Text = @"Resume";
        this.ResumeButton.Visual.X = 0f;
        this.ResumeButton.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.ResumeButton.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.RestartButton.Text = @"Restart";
        this.RestartButton.Visual.X = 0f;
        this.RestartButton.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.RestartButton.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.QrCode.Height = 220f;
        this.QrCode.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.QrCode.Width = 220f;
        this.QrCode.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        this.QrCode.X = 0f;
        this.QrCode.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.QrCode.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.QrCaption.Blue = 240;
        this.QrCaption.FontSize = 18;
        this.QrCaption.Green = 162;
        this.QrCaption.Height = 0f;
        this.QrCaption.HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        ((TextRuntime)this.QrCaption).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.QrCaption.Red = 185;
        this.QrCaption.Text = @"Scan to play";
        this.QrCaption.Width = 0f;
        this.QrCaption.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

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
