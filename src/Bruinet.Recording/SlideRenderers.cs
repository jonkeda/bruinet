using System.Reflection;

namespace Bruinet.Recording;

/// <summary>Draws an HTML page as a picture: how a video's slides are made (AD-047).</summary>
public interface ISlideRenderer
{
    /// <summary>Draws the page at <paramref name="htmlPath"/> into a PNG of the given size.</summary>
    /// <param name="htmlPath">The page, a full path.</param>
    /// <param name="pngPath">Where the picture is written.</param>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <param name="cancellationToken">Stops the drawing.</param>
    Task RenderAsync(string htmlPath, string pngPath, int width, int height, CancellationToken cancellationToken = default);
}

/// <summary>Finds the slide renderer a package declares with <see cref="SlideRendererAttribute"/>.</summary>
public static class SlideRenderers
{
    // The package that draws slides, loaded when the run has it (RecordingPackages).
    private static readonly string[] KnownPackages = ["Bruinet.Html.Playwright"];

    /// <summary>The first declared renderer; null when no loaded package declares one.</summary>
    public static ISlideRenderer? Discover()
    {
        RecordingPackages.Load(KnownPackages);
        return AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(assembly => assembly.GetCustomAttributes<SlideRendererAttribute>())
            .OrderBy(attribute => attribute.Order)
            .Select(attribute => (ISlideRenderer)Activator.CreateInstance(attribute.RendererType)!)
            .FirstOrDefault();
    }

    /// <summary>What to do when no renderer is found.</summary>
    public const string HowToGet = "No slide renderer is loaded: reference Bruinet.Html.Playwright from the suite (or put it in BRUINET_RECORDERS) and install its Chromium.";
}

/// <summary>Declares a slide renderer that <see cref="SlideRenderers.Discover"/> finds; it needs a public parameterless constructor.</summary>
/// <param name="rendererType">The renderer's type, an <see cref="ISlideRenderer"/>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class SlideRendererAttribute(Type rendererType) : Attribute
{
    /// <summary>The renderer's type.</summary>
    public Type RendererType { get; } = rendererType;

    /// <summary>Which declared renderer wins: lower first.</summary>
    public int Order { get; init; }
}
