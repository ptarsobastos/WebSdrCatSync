namespace WebSdrCatSync;

internal sealed class K1RaAdapter : WebSdrAdapterBase
{
    public override string DisplayName => "K1RA";

    protected override Uri SiteOrigin { get; } = new("http://websdr.k1ra.us:8901/");
}
