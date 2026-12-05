using PbForMac.Models;
namespace PbForMac.ViewModels.Visuals;
public sealed class ImageVisualViewModel(VisualDefinition definition, ReportViewModel owner) : VisualViewModel(definition, owner)
{
    public override string AutoTitle => ImageAsset?.Name ?? "Изображение / GIF";
    public override bool ShowsCategory => false;
    public override bool ShowsValues => false;
    public override bool ShowsAggregation => false;
    public override bool ShowsTopN => false;
    protected override void RefreshCore()
    {
        if (ImageAsset is null) Message = "Выберите изображение или GIF в панели справа";
    }
}
