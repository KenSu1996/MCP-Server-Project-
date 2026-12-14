using Piranha.Extend;
using Piranha.Extend.Fields;

namespace GameStore.Api.Models;

[BlockType(
    Name = "Button",
    Category = "Content",
    Icon = "fas fa-link"
)]
public class ButtonBlock : Block
{
    public StringField Text { get; set; } = new();

    public PageField TargetPage { get; set; } = new();

    public StringField Url { get; set; } = new();

    public CheckBoxField OpenInNewTab { get; set; } = new();
}