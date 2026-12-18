using System.Reflection;
using System.Windows.Forms;

namespace GtkWinForms.Tests.System.Windows.Forms;

/// <summary>
/// These <c>OnXxx</c> raisers are <c>protected</c> in WinForms. Declaring them <c>protected internal</c> made them
/// callable from the library's own assembly and its friends, and a subclass could not override them with the
/// WinForms signature inside that assembly.
/// </summary>
public class EventRaiserAccessibilityFunctionalTests
{
    [Theory]
    [InlineData(typeof(Control), "OnClick")]
    [InlineData(typeof(Binding), "OnBindingComplete")]
    [InlineData(typeof(LinkLabel), "OnLinkClicked")]
    [InlineData(typeof(TabControl), "OnDrawItem")]
    [InlineData(typeof(UserControl), "OnLoad")]
    [InlineData(typeof(LinkLabel), "OnClick")]
    [InlineData(typeof(ToolStrip), "OnClick")]
    public void Raiser_IsProtectedVirtual(Type type, string name)
    {
        var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!;

        Assert.NotNull(method);
        Assert.True(method.IsFamily, $"{type.Name}.{name} should be protected");
        Assert.False(method.IsAssembly || method.IsPublic);
        Assert.True(method.IsVirtual);
    }
}
