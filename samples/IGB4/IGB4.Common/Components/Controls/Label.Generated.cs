//Code for Controls/Label (Text)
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
[global::Gum.DataTypes.GumElement("Controls/Label")]
partial class Label : global::Gum.Forms.Controls.Label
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
            var visual = new global::Gum.GueDeriving.TextRuntime();
            var element = ObjectFinder.Self.GetRequiredElementSave("Controls/Label");
            element.SetGraphicalUiElement(visual, global::RenderingLibrary.SystemManagers.Default);
            if(createForms) visual.FormsControlAsObject = new Label(visual);
            return visual;
        });
        global::Gum.Forms.Controls.FrameworkElement.DefaultFormsTemplates[typeof(Label)] = template;
        ElementSaveExtensions.RegisterGueInstantiation("Controls/Label", () => 
        {
            var gue = template.CreateContent(null, true) as InteractiveGue;
            return gue;
        });
    }

    public Label(InteractiveGue visual) : base(visual)
    {
        InitializeInstancesFromVisual();
        ReactToGeneratedVisual();
        CustomInitialize();
    }
    public Label() : base(new global::Gum.GueDeriving.TextRuntime())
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
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).ExposeChildrenEvents = false;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).CustomFontFile = @"";
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowAlpha = 255;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowBlue = 0;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowBlur = 3f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowGreen = 0;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowOffsetX = 0f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowOffsetY = 3f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).DropshadowRed = 0;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).Font = @"Fonts/LiberationSans-Regular.ttf";
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).FontScale = 1f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).FontSize = 18;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).HasDropshadow = false;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).Height = 50f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).HeightUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).IsBold = false;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).IsItalic = false;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).LineHeightMultiplier = 1f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).OutlineThickness = 0;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).Text = @"Hello";
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).UseCustomFont = false;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).UseFontSmoothing = true;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).Width = 100f;
                ((global::Gum.GueDeriving.TextRuntime)this.Visual).WidthUnits = global::Gum.DataTypes.DimensionUnitType.Absolute;
            }
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).Blue = 255;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).CustomFontFile = @"";
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).Font = @"Fonts/LiberationSans-Regular.ttf";
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).FontScale = 1f;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).FontSize = 14;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).Green = 255;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).Height = 0f;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).HeightUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).IsBold = true;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).IsItalic = false;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).LineHeightMultiplier = 1f;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).Red = 255;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).UseCustomFont = false;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).Width = 0f;
            ((global::Gum.GueDeriving.TextRuntime)this.Visual).WidthUnits = global::Gum.DataTypes.DimensionUnitType.RelativeToChildren;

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
    }
    protected virtual void InitializeInstancesFromVisual()
    {
    }
    protected virtual global::Gum.DataTypes.ElementSave GetGumElementSave() => global::Gum.Managers.ObjectFinder.Self.GetElementSave("Controls/Label");
    protected virtual void AssignParents()
    {
    }
    protected virtual void ApplyDefaultVariables()
    {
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
