using System.ComponentModel;
using System.Drawing.Design;
using System.Web.UI;
using System.Web.UI.Design;

namespace FrameworkLib
{
    // A prebuilt control as third-party Web Forms controls of .NET Framework's time were (BasicFrame's BasicDatePicker in
    // DasBlog): its designer and its property's editor named by type, System.Design's ControlDesigner and System.Drawing's
    // UITypeEditor, which .NET doesn't have. On .NET Framework they only matter to a designer; a page with the control
    // parses and runs (#257).
    [Designer(typeof(PickerDesigner))]
    [ToolboxData("<{0}:Picker runat=\"server\" />")]
    public class Picker : Control
    {
        [Editor(typeof(PickerEditor), typeof(UITypeEditor))]
        public string Value { get; set; }

        protected override void Render(HtmlTextWriter writer)
        {
            writer.Write("picker: " + Value);
        }
    }

    public class PickerDesigner : ControlDesigner
    {
        public override string GetDesignTimeHtml()
        {
            return "<b>Picker</b>";
        }
    }

    public class PickerEditor : UITypeEditor
    {
    }
}
