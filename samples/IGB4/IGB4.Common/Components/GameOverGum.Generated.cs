//Code for GameOverGum (Container)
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
[global::Gum.DataTypes.GumElement("GameOverGum")]
partial class GameOverGum : global::Gum.Forms.Controls.FrameworkElement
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
            var element = ObjectFinder.Self.GetRequiredElementSave("GameOverGum");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new GameOverGum(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(GameOverGum)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("GameOverGum", () => 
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
    public ContainerRuntime ScoreRow { get; protected set; }
    public TextRuntime ScoreLabel { get; protected set; }
    public TextRuntime ScoreValue { get; protected set; }
    public ContainerRuntime BestStreakRow { get; protected set; }
    public TextRuntime BestStreakLabel { get; protected set; }
    public TextRuntime BestStreakValue { get; protected set; }
    public ContainerRuntime BallsClearedRow { get; protected set; }
    public TextRuntime BallsClearedLabel { get; protected set; }
    public TextRuntime BallsClearedValue { get; protected set; }
    public ContainerRuntime TimeSurvivedRow { get; protected set; }
    public TextRuntime TimeSurvivedLabel { get; protected set; }
    public TextRuntime TimeSurvivedValue { get; protected set; }
    public PillButtonGum PlayAgainButton { get; protected set; }

    public GameOverGum(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public GameOverGum() : base(new ContainerRuntime())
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
        ScoreRow = new global::Gum.GueDeriving.ContainerRuntime();
        ScoreRow.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (ScoreRow.ElementSave != null) ScoreRow.AddStatesAndCategoriesRecursivelyToGue(ScoreRow.ElementSave);
        if (ScoreRow.ElementSave != null)
        {
            this.ScoreRow.IsRenderTarget = false;
        }
        ScoreRow.AfterFullCreation();
        ScoreRow.Tag = this.Visual.ElementSave?.GetInstance("ScoreRow");
        ScoreRow.ElementGueContainingThis = this.Visual;
        ScoreRow.Name = "ScoreRow";
        ScoreLabel = new global::Gum.GueDeriving.TextRuntime();
        ScoreLabel.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (ScoreLabel.ElementSave != null) ScoreLabel.AddStatesAndCategoriesRecursivelyToGue(ScoreLabel.ElementSave);
        if (ScoreLabel.ElementSave != null)
        {
            this.ScoreLabel.ExposeChildrenEvents = false;
            this.ScoreLabel.CustomFontFile = @"";
            this.ScoreLabel.DropshadowAlpha = 255;
            this.ScoreLabel.DropshadowBlue = 0;
            this.ScoreLabel.DropshadowBlur = 3f;
            this.ScoreLabel.DropshadowGreen = 0;
            this.ScoreLabel.DropshadowOffsetX = 0f;
            this.ScoreLabel.DropshadowOffsetY = 3f;
            this.ScoreLabel.DropshadowRed = 0;
            this.ScoreLabel.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.ScoreLabel.FontScale = 1f;
            this.ScoreLabel.FontSize = 18;
            this.ScoreLabel.HasDropshadow = false;
            this.ScoreLabel.Height = 50f;
            this.ScoreLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.ScoreLabel.IsBold = false;
            this.ScoreLabel.IsItalic = false;
            this.ScoreLabel.LineHeightMultiplier = 1f;
            this.ScoreLabel.OutlineThickness = 0;
            this.ScoreLabel.Text = @"Hello";
            this.ScoreLabel.UseCustomFont = false;
            this.ScoreLabel.UseFontSmoothing = true;
            this.ScoreLabel.Width = 100f;
            this.ScoreLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        ScoreLabel.AfterFullCreation();
        ScoreLabel.Tag = this.Visual.ElementSave?.GetInstance("ScoreLabel");
        ScoreLabel.ElementGueContainingThis = this.Visual;
        ScoreLabel.Name = "ScoreLabel";
        ScoreValue = new global::Gum.GueDeriving.TextRuntime();
        ScoreValue.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (ScoreValue.ElementSave != null) ScoreValue.AddStatesAndCategoriesRecursivelyToGue(ScoreValue.ElementSave);
        if (ScoreValue.ElementSave != null)
        {
            this.ScoreValue.ExposeChildrenEvents = false;
            this.ScoreValue.CustomFontFile = @"";
            this.ScoreValue.DropshadowAlpha = 255;
            this.ScoreValue.DropshadowBlue = 0;
            this.ScoreValue.DropshadowBlur = 3f;
            this.ScoreValue.DropshadowGreen = 0;
            this.ScoreValue.DropshadowOffsetX = 0f;
            this.ScoreValue.DropshadowOffsetY = 3f;
            this.ScoreValue.DropshadowRed = 0;
            this.ScoreValue.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.ScoreValue.FontScale = 1f;
            this.ScoreValue.FontSize = 18;
            this.ScoreValue.HasDropshadow = false;
            this.ScoreValue.Height = 50f;
            this.ScoreValue.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.ScoreValue.IsBold = false;
            this.ScoreValue.IsItalic = false;
            this.ScoreValue.LineHeightMultiplier = 1f;
            this.ScoreValue.OutlineThickness = 0;
            this.ScoreValue.Text = @"Hello";
            this.ScoreValue.UseCustomFont = false;
            this.ScoreValue.UseFontSmoothing = true;
            this.ScoreValue.Width = 100f;
            this.ScoreValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        ScoreValue.AfterFullCreation();
        ScoreValue.Tag = this.Visual.ElementSave?.GetInstance("ScoreValue");
        ScoreValue.ElementGueContainingThis = this.Visual;
        ScoreValue.Name = "ScoreValue";
        BestStreakRow = new global::Gum.GueDeriving.ContainerRuntime();
        BestStreakRow.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (BestStreakRow.ElementSave != null) BestStreakRow.AddStatesAndCategoriesRecursivelyToGue(BestStreakRow.ElementSave);
        if (BestStreakRow.ElementSave != null)
        {
            this.BestStreakRow.IsRenderTarget = false;
        }
        BestStreakRow.AfterFullCreation();
        BestStreakRow.Tag = this.Visual.ElementSave?.GetInstance("BestStreakRow");
        BestStreakRow.ElementGueContainingThis = this.Visual;
        BestStreakRow.Name = "BestStreakRow";
        BestStreakLabel = new global::Gum.GueDeriving.TextRuntime();
        BestStreakLabel.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (BestStreakLabel.ElementSave != null) BestStreakLabel.AddStatesAndCategoriesRecursivelyToGue(BestStreakLabel.ElementSave);
        if (BestStreakLabel.ElementSave != null)
        {
            this.BestStreakLabel.ExposeChildrenEvents = false;
            this.BestStreakLabel.CustomFontFile = @"";
            this.BestStreakLabel.DropshadowAlpha = 255;
            this.BestStreakLabel.DropshadowBlue = 0;
            this.BestStreakLabel.DropshadowBlur = 3f;
            this.BestStreakLabel.DropshadowGreen = 0;
            this.BestStreakLabel.DropshadowOffsetX = 0f;
            this.BestStreakLabel.DropshadowOffsetY = 3f;
            this.BestStreakLabel.DropshadowRed = 0;
            this.BestStreakLabel.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.BestStreakLabel.FontScale = 1f;
            this.BestStreakLabel.FontSize = 18;
            this.BestStreakLabel.HasDropshadow = false;
            this.BestStreakLabel.Height = 50f;
            this.BestStreakLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.BestStreakLabel.IsBold = false;
            this.BestStreakLabel.IsItalic = false;
            this.BestStreakLabel.LineHeightMultiplier = 1f;
            this.BestStreakLabel.OutlineThickness = 0;
            this.BestStreakLabel.Text = @"Hello";
            this.BestStreakLabel.UseCustomFont = false;
            this.BestStreakLabel.UseFontSmoothing = true;
            this.BestStreakLabel.Width = 100f;
            this.BestStreakLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        BestStreakLabel.AfterFullCreation();
        BestStreakLabel.Tag = this.Visual.ElementSave?.GetInstance("BestStreakLabel");
        BestStreakLabel.ElementGueContainingThis = this.Visual;
        BestStreakLabel.Name = "BestStreakLabel";
        BestStreakValue = new global::Gum.GueDeriving.TextRuntime();
        BestStreakValue.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (BestStreakValue.ElementSave != null) BestStreakValue.AddStatesAndCategoriesRecursivelyToGue(BestStreakValue.ElementSave);
        if (BestStreakValue.ElementSave != null)
        {
            this.BestStreakValue.ExposeChildrenEvents = false;
            this.BestStreakValue.CustomFontFile = @"";
            this.BestStreakValue.DropshadowAlpha = 255;
            this.BestStreakValue.DropshadowBlue = 0;
            this.BestStreakValue.DropshadowBlur = 3f;
            this.BestStreakValue.DropshadowGreen = 0;
            this.BestStreakValue.DropshadowOffsetX = 0f;
            this.BestStreakValue.DropshadowOffsetY = 3f;
            this.BestStreakValue.DropshadowRed = 0;
            this.BestStreakValue.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.BestStreakValue.FontScale = 1f;
            this.BestStreakValue.FontSize = 18;
            this.BestStreakValue.HasDropshadow = false;
            this.BestStreakValue.Height = 50f;
            this.BestStreakValue.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.BestStreakValue.IsBold = false;
            this.BestStreakValue.IsItalic = false;
            this.BestStreakValue.LineHeightMultiplier = 1f;
            this.BestStreakValue.OutlineThickness = 0;
            this.BestStreakValue.Text = @"Hello";
            this.BestStreakValue.UseCustomFont = false;
            this.BestStreakValue.UseFontSmoothing = true;
            this.BestStreakValue.Width = 100f;
            this.BestStreakValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        BestStreakValue.AfterFullCreation();
        BestStreakValue.Tag = this.Visual.ElementSave?.GetInstance("BestStreakValue");
        BestStreakValue.ElementGueContainingThis = this.Visual;
        BestStreakValue.Name = "BestStreakValue";
        BallsClearedRow = new global::Gum.GueDeriving.ContainerRuntime();
        BallsClearedRow.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (BallsClearedRow.ElementSave != null) BallsClearedRow.AddStatesAndCategoriesRecursivelyToGue(BallsClearedRow.ElementSave);
        if (BallsClearedRow.ElementSave != null)
        {
            this.BallsClearedRow.IsRenderTarget = false;
        }
        BallsClearedRow.AfterFullCreation();
        BallsClearedRow.Tag = this.Visual.ElementSave?.GetInstance("BallsClearedRow");
        BallsClearedRow.ElementGueContainingThis = this.Visual;
        BallsClearedRow.Name = "BallsClearedRow";
        BallsClearedLabel = new global::Gum.GueDeriving.TextRuntime();
        BallsClearedLabel.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (BallsClearedLabel.ElementSave != null) BallsClearedLabel.AddStatesAndCategoriesRecursivelyToGue(BallsClearedLabel.ElementSave);
        if (BallsClearedLabel.ElementSave != null)
        {
            this.BallsClearedLabel.ExposeChildrenEvents = false;
            this.BallsClearedLabel.CustomFontFile = @"";
            this.BallsClearedLabel.DropshadowAlpha = 255;
            this.BallsClearedLabel.DropshadowBlue = 0;
            this.BallsClearedLabel.DropshadowBlur = 3f;
            this.BallsClearedLabel.DropshadowGreen = 0;
            this.BallsClearedLabel.DropshadowOffsetX = 0f;
            this.BallsClearedLabel.DropshadowOffsetY = 3f;
            this.BallsClearedLabel.DropshadowRed = 0;
            this.BallsClearedLabel.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.BallsClearedLabel.FontScale = 1f;
            this.BallsClearedLabel.FontSize = 18;
            this.BallsClearedLabel.HasDropshadow = false;
            this.BallsClearedLabel.Height = 50f;
            this.BallsClearedLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.BallsClearedLabel.IsBold = false;
            this.BallsClearedLabel.IsItalic = false;
            this.BallsClearedLabel.LineHeightMultiplier = 1f;
            this.BallsClearedLabel.OutlineThickness = 0;
            this.BallsClearedLabel.Text = @"Hello";
            this.BallsClearedLabel.UseCustomFont = false;
            this.BallsClearedLabel.UseFontSmoothing = true;
            this.BallsClearedLabel.Width = 100f;
            this.BallsClearedLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        BallsClearedLabel.AfterFullCreation();
        BallsClearedLabel.Tag = this.Visual.ElementSave?.GetInstance("BallsClearedLabel");
        BallsClearedLabel.ElementGueContainingThis = this.Visual;
        BallsClearedLabel.Name = "BallsClearedLabel";
        BallsClearedValue = new global::Gum.GueDeriving.TextRuntime();
        BallsClearedValue.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (BallsClearedValue.ElementSave != null) BallsClearedValue.AddStatesAndCategoriesRecursivelyToGue(BallsClearedValue.ElementSave);
        if (BallsClearedValue.ElementSave != null)
        {
            this.BallsClearedValue.ExposeChildrenEvents = false;
            this.BallsClearedValue.CustomFontFile = @"";
            this.BallsClearedValue.DropshadowAlpha = 255;
            this.BallsClearedValue.DropshadowBlue = 0;
            this.BallsClearedValue.DropshadowBlur = 3f;
            this.BallsClearedValue.DropshadowGreen = 0;
            this.BallsClearedValue.DropshadowOffsetX = 0f;
            this.BallsClearedValue.DropshadowOffsetY = 3f;
            this.BallsClearedValue.DropshadowRed = 0;
            this.BallsClearedValue.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.BallsClearedValue.FontScale = 1f;
            this.BallsClearedValue.FontSize = 18;
            this.BallsClearedValue.HasDropshadow = false;
            this.BallsClearedValue.Height = 50f;
            this.BallsClearedValue.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.BallsClearedValue.IsBold = false;
            this.BallsClearedValue.IsItalic = false;
            this.BallsClearedValue.LineHeightMultiplier = 1f;
            this.BallsClearedValue.OutlineThickness = 0;
            this.BallsClearedValue.Text = @"Hello";
            this.BallsClearedValue.UseCustomFont = false;
            this.BallsClearedValue.UseFontSmoothing = true;
            this.BallsClearedValue.Width = 100f;
            this.BallsClearedValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        BallsClearedValue.AfterFullCreation();
        BallsClearedValue.Tag = this.Visual.ElementSave?.GetInstance("BallsClearedValue");
        BallsClearedValue.ElementGueContainingThis = this.Visual;
        BallsClearedValue.Name = "BallsClearedValue";
        TimeSurvivedRow = new global::Gum.GueDeriving.ContainerRuntime();
        TimeSurvivedRow.ElementSave = ObjectFinder.Self.GetStandardElement("Container");
        if (TimeSurvivedRow.ElementSave != null) TimeSurvivedRow.AddStatesAndCategoriesRecursivelyToGue(TimeSurvivedRow.ElementSave);
        if (TimeSurvivedRow.ElementSave != null)
        {
            this.TimeSurvivedRow.IsRenderTarget = false;
        }
        TimeSurvivedRow.AfterFullCreation();
        TimeSurvivedRow.Tag = this.Visual.ElementSave?.GetInstance("TimeSurvivedRow");
        TimeSurvivedRow.ElementGueContainingThis = this.Visual;
        TimeSurvivedRow.Name = "TimeSurvivedRow";
        TimeSurvivedLabel = new global::Gum.GueDeriving.TextRuntime();
        TimeSurvivedLabel.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TimeSurvivedLabel.ElementSave != null) TimeSurvivedLabel.AddStatesAndCategoriesRecursivelyToGue(TimeSurvivedLabel.ElementSave);
        if (TimeSurvivedLabel.ElementSave != null)
        {
            this.TimeSurvivedLabel.ExposeChildrenEvents = false;
            this.TimeSurvivedLabel.CustomFontFile = @"";
            this.TimeSurvivedLabel.DropshadowAlpha = 255;
            this.TimeSurvivedLabel.DropshadowBlue = 0;
            this.TimeSurvivedLabel.DropshadowBlur = 3f;
            this.TimeSurvivedLabel.DropshadowGreen = 0;
            this.TimeSurvivedLabel.DropshadowOffsetX = 0f;
            this.TimeSurvivedLabel.DropshadowOffsetY = 3f;
            this.TimeSurvivedLabel.DropshadowRed = 0;
            this.TimeSurvivedLabel.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TimeSurvivedLabel.FontScale = 1f;
            this.TimeSurvivedLabel.FontSize = 18;
            this.TimeSurvivedLabel.HasDropshadow = false;
            this.TimeSurvivedLabel.Height = 50f;
            this.TimeSurvivedLabel.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TimeSurvivedLabel.IsBold = false;
            this.TimeSurvivedLabel.IsItalic = false;
            this.TimeSurvivedLabel.LineHeightMultiplier = 1f;
            this.TimeSurvivedLabel.OutlineThickness = 0;
            this.TimeSurvivedLabel.Text = @"Hello";
            this.TimeSurvivedLabel.UseCustomFont = false;
            this.TimeSurvivedLabel.UseFontSmoothing = true;
            this.TimeSurvivedLabel.Width = 100f;
            this.TimeSurvivedLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TimeSurvivedLabel.AfterFullCreation();
        TimeSurvivedLabel.Tag = this.Visual.ElementSave?.GetInstance("TimeSurvivedLabel");
        TimeSurvivedLabel.ElementGueContainingThis = this.Visual;
        TimeSurvivedLabel.Name = "TimeSurvivedLabel";
        TimeSurvivedValue = new global::Gum.GueDeriving.TextRuntime();
        TimeSurvivedValue.ElementSave = ObjectFinder.Self.GetStandardElement("Text");
        if (TimeSurvivedValue.ElementSave != null) TimeSurvivedValue.AddStatesAndCategoriesRecursivelyToGue(TimeSurvivedValue.ElementSave);
        if (TimeSurvivedValue.ElementSave != null)
        {
            this.TimeSurvivedValue.ExposeChildrenEvents = false;
            this.TimeSurvivedValue.CustomFontFile = @"";
            this.TimeSurvivedValue.DropshadowAlpha = 255;
            this.TimeSurvivedValue.DropshadowBlue = 0;
            this.TimeSurvivedValue.DropshadowBlur = 3f;
            this.TimeSurvivedValue.DropshadowGreen = 0;
            this.TimeSurvivedValue.DropshadowOffsetX = 0f;
            this.TimeSurvivedValue.DropshadowOffsetY = 3f;
            this.TimeSurvivedValue.DropshadowRed = 0;
            this.TimeSurvivedValue.Font = @"Fonts/LiberationSans-Regular.ttf";
            this.TimeSurvivedValue.FontScale = 1f;
            this.TimeSurvivedValue.FontSize = 18;
            this.TimeSurvivedValue.HasDropshadow = false;
            this.TimeSurvivedValue.Height = 50f;
            this.TimeSurvivedValue.HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            this.TimeSurvivedValue.IsBold = false;
            this.TimeSurvivedValue.IsItalic = false;
            this.TimeSurvivedValue.LineHeightMultiplier = 1f;
            this.TimeSurvivedValue.OutlineThickness = 0;
            this.TimeSurvivedValue.Text = @"Hello";
            this.TimeSurvivedValue.UseCustomFont = false;
            this.TimeSurvivedValue.UseFontSmoothing = true;
            this.TimeSurvivedValue.Width = 100f;
            this.TimeSurvivedValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
        }
        TimeSurvivedValue.AfterFullCreation();
        TimeSurvivedValue.Tag = this.Visual.ElementSave?.GetInstance("TimeSurvivedValue");
        TimeSurvivedValue.ElementGueContainingThis = this.Visual;
        TimeSurvivedValue.Name = "TimeSurvivedValue";
        PlayAgainButton = new IGB4.Components.PillButtonGum();
        PlayAgainButton.Visual.Tag = this.Visual.ElementSave?.GetInstance("PlayAgainButton");
        PlayAgainButton.Visual.ElementGueContainingThis = this.Visual;
        PlayAgainButton.Name = "PlayAgainButton";
    }
    protected virtual void InitializeInstancesFromVisual()
    {
        Dim = this.Visual?.GetGraphicalUiElementByName("Dim") as global::Gum.GueDeriving.RectangleRuntime;
        Panel = this.Visual?.GetGraphicalUiElementByName("Panel") as global::Gum.GueDeriving.ContainerRuntime;
        PanelBackground = this.Visual?.GetGraphicalUiElementByName("PanelBackground") as global::Gum.GueDeriving.RectangleRuntime;
        Content = this.Visual?.GetGraphicalUiElementByName("Content") as global::Gum.GueDeriving.ContainerRuntime;
        TitleText = this.Visual?.GetGraphicalUiElementByName("TitleText") as global::Gum.GueDeriving.TextRuntime;
        ScoreRow = this.Visual?.GetGraphicalUiElementByName("ScoreRow") as global::Gum.GueDeriving.ContainerRuntime;
        ScoreLabel = this.Visual?.GetGraphicalUiElementByName("ScoreLabel") as global::Gum.GueDeriving.TextRuntime;
        ScoreValue = this.Visual?.GetGraphicalUiElementByName("ScoreValue") as global::Gum.GueDeriving.TextRuntime;
        BestStreakRow = this.Visual?.GetGraphicalUiElementByName("BestStreakRow") as global::Gum.GueDeriving.ContainerRuntime;
        BestStreakLabel = this.Visual?.GetGraphicalUiElementByName("BestStreakLabel") as global::Gum.GueDeriving.TextRuntime;
        BestStreakValue = this.Visual?.GetGraphicalUiElementByName("BestStreakValue") as global::Gum.GueDeriving.TextRuntime;
        BallsClearedRow = this.Visual?.GetGraphicalUiElementByName("BallsClearedRow") as global::Gum.GueDeriving.ContainerRuntime;
        BallsClearedLabel = this.Visual?.GetGraphicalUiElementByName("BallsClearedLabel") as global::Gum.GueDeriving.TextRuntime;
        BallsClearedValue = this.Visual?.GetGraphicalUiElementByName("BallsClearedValue") as global::Gum.GueDeriving.TextRuntime;
        TimeSurvivedRow = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedRow") as global::Gum.GueDeriving.ContainerRuntime;
        TimeSurvivedLabel = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedLabel") as global::Gum.GueDeriving.TextRuntime;
        TimeSurvivedValue = this.Visual?.GetGraphicalUiElementByName("TimeSurvivedValue") as global::Gum.GueDeriving.TextRuntime;
        PlayAgainButton = global::Gum.Forms.GraphicalUiElementFormsExtensions.FindFormsControl<PillButtonGum>(this.Visual,"PlayAgainButton");
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("GameOverGum");
    protected virtual void AssignParents()
    {
        this.Visual.AddChild(this.Dim);
        this.Visual.AddChild(this.Panel);
        Panel.AddChild(PanelBackground);
        Panel.AddChild(Content);
        Content.AddChild(TitleText);
        Content.AddChild(ScoreRow);
        ScoreRow.AddChild(ScoreLabel);
        ScoreRow.AddChild(ScoreValue);
        Content.AddChild(BestStreakRow);
        BestStreakRow.AddChild(BestStreakLabel);
        BestStreakRow.AddChild(BestStreakValue);
        Content.AddChild(BallsClearedRow);
        BallsClearedRow.AddChild(BallsClearedLabel);
        BallsClearedRow.AddChild(BallsClearedValue);
        Content.AddChild(TimeSurvivedRow);
        TimeSurvivedRow.AddChild(TimeSurvivedLabel);
        TimeSurvivedRow.AddChild(TimeSurvivedValue);
        Content.AddChild(PlayAgainButton.Visual);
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
        this.Panel.Width = 340f;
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

        this.TitleText.Blue = 200;
        this.TitleText.FontSize = 36;
        this.TitleText.Green = 182;
        ((TextRuntime)this.TitleText).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.TitleText.Red = 247;
        this.TitleText.Text = @"Game Over";
        this.TitleText.Width = 0f;
        this.TitleText.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.ScoreRow.Height = 30f;
        this.ScoreRow.Width = 0f;
        this.ScoreRow.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.ScoreLabel.Blue = 232;
        this.ScoreLabel.FontSize = 20;
        this.ScoreLabel.Green = 192;
        this.ScoreLabel.Red = 201;
        this.ScoreLabel.Text = @"Score";
        this.ScoreLabel.Width = 0f;
        this.ScoreLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ScoreLabel.Y = 0f;
        this.ScoreLabel.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.ScoreLabel.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.ScoreValue.FontSize = 22;
        ((TextRuntime)this.ScoreValue).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.ScoreValue.Text = @"0";
        this.ScoreValue.Width = 0f;
        this.ScoreValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.ScoreValue.X = 0f;
        this.ScoreValue.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.ScoreValue.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.ScoreValue.Y = 0f;
        this.ScoreValue.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.ScoreValue.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.BestStreakRow.Height = 30f;
        this.BestStreakRow.Width = 0f;
        this.BestStreakRow.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.BestStreakLabel.Blue = 232;
        this.BestStreakLabel.FontSize = 20;
        this.BestStreakLabel.Green = 192;
        this.BestStreakLabel.Red = 201;
        this.BestStreakLabel.Text = @"Best streak";
        this.BestStreakLabel.Width = 0f;
        this.BestStreakLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.BestStreakLabel.Y = 0f;
        this.BestStreakLabel.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.BestStreakLabel.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.BestStreakValue.FontSize = 22;
        ((TextRuntime)this.BestStreakValue).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.BestStreakValue.Text = @"0";
        this.BestStreakValue.Width = 0f;
        this.BestStreakValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.BestStreakValue.X = 0f;
        this.BestStreakValue.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.BestStreakValue.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.BestStreakValue.Y = 0f;
        this.BestStreakValue.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.BestStreakValue.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.BallsClearedRow.Height = 30f;
        this.BallsClearedRow.Width = 0f;
        this.BallsClearedRow.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.BallsClearedLabel.Blue = 232;
        this.BallsClearedLabel.FontSize = 20;
        this.BallsClearedLabel.Green = 192;
        this.BallsClearedLabel.Red = 201;
        this.BallsClearedLabel.Text = @"Balls cleared";
        this.BallsClearedLabel.Width = 0f;
        this.BallsClearedLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.BallsClearedLabel.Y = 0f;
        this.BallsClearedLabel.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.BallsClearedLabel.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.BallsClearedValue.FontSize = 22;
        ((TextRuntime)this.BallsClearedValue).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.BallsClearedValue.Text = @"0";
        this.BallsClearedValue.Width = 0f;
        this.BallsClearedValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.BallsClearedValue.X = 0f;
        this.BallsClearedValue.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.BallsClearedValue.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.BallsClearedValue.Y = 0f;
        this.BallsClearedValue.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.BallsClearedValue.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.TimeSurvivedRow.Height = 30f;
        this.TimeSurvivedRow.Width = 0f;
        this.TimeSurvivedRow.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToParent;

        this.TimeSurvivedLabel.Blue = 232;
        this.TimeSurvivedLabel.FontSize = 20;
        this.TimeSurvivedLabel.Green = 192;
        this.TimeSurvivedLabel.Red = 201;
        this.TimeSurvivedLabel.Text = @"Time survived";
        this.TimeSurvivedLabel.Width = 0f;
        this.TimeSurvivedLabel.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.TimeSurvivedLabel.Y = 0f;
        this.TimeSurvivedLabel.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TimeSurvivedLabel.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.TimeSurvivedValue.FontSize = 22;
        ((TextRuntime)this.TimeSurvivedValue).HorizontalAlignment = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.TimeSurvivedValue.Text = @"0:00";
        this.TimeSurvivedValue.Width = 0f;
        this.TimeSurvivedValue.WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
        this.TimeSurvivedValue.X = 0f;
        this.TimeSurvivedValue.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Right;
        this.TimeSurvivedValue.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromLarge;
        this.TimeSurvivedValue.Y = 0f;
        this.TimeSurvivedValue.YOrigin = global::RenderingLibrary.Graphics.VerticalAlignment.Center;
        this.TimeSurvivedValue.YUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

        this.PlayAgainButton.Text = @"Play again";
        this.PlayAgainButton.Visual.X = 0f;
        this.PlayAgainButton.Visual.XOrigin = global::RenderingLibrary.Graphics.HorizontalAlignment.Center;
        this.PlayAgainButton.Visual.XUnits = global::Gum.Converters.GeneralUnitType.PixelsFromMiddle;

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
