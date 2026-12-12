using System.Reflection;

namespace Bruinet.Recording;

/// <summary>A page to draw as the frames of a video: one picture for each moment, on a clock the renderer sets.</summary>
/// <param name="HtmlPath">The page, a full path.</param>
/// <param name="Folder">Where the pictures go, as <see cref="FilePattern"/>.</param>
/// <param name="Width">A picture's width in pixels.</param>
/// <param name="Height">A picture's height in pixels.</param>
/// <param name="FramesPerSecond">How many pictures a second.</param>
/// <param name="Duration">How long the page plays.</param>
public sealed record FrameRequest(string HtmlPath, string Folder, int Width, int Height, int FramesPerSecond, TimeSpan Duration)
{
    /// <summary>The pictures' file names, as ffmpeg reads a numbered sequence: <c>frame-00000.png</c>, ...</summary>
    public const string FilePattern = "frame-%05d.png";

    /// <summary>Whether the page's background is left out, so the pictures can be laid over a video.</summary>
    public bool Transparent { get; init; }

    /// <summary>JSON the page finds as <c>window.bruinetData</c> before any of its script runs; null for none.</summary>
    public string? Data { get; init; }

    /// <summary>How many pictures the request asks for: at least one.</summary>
    public int Frames => Math.Max(1, (int)Math.Ceiling(Duration.TotalSeconds * FramesPerSecond));

    /// <summary>A picture's file, by its number from 0.</summary>
    /// <param name="number">The picture's number.</param>
    public string FramePath(int number) => Path.Combine(Folder, $"frame-{number:00000}.png");
}

/// <summary>
/// Draws a page as the frames of a video. The page does not run on a clock of its own: before each
/// picture every animation of the page is set to that picture's time, and the page's
/// <c>window.bruinetFrame(seconds)</c> is called when it has one. So the same page gives the same
/// pictures on any machine, however long a picture takes to draw.
/// </summary>
public interface IFrameRenderer
{
    /// <summary>Draws the request's pictures.</summary>
    /// <param name="request">The page, where its pictures go, and how many.</param>
    /// <param name="cancellationToken">Stops the drawing.</param>
    Task RenderAsync(FrameRequest request, CancellationToken cancellationToken = default);

    /// <summary>Draws the request's pictures, and answers what the page says it could not show: its
    /// <c>window.bruinetLeftOut</c> once it has drawn itself. Null when all is shown, and from a renderer that does not ask.</summary>
    /// <param name="request">The page, where its pictures go, and how many.</param>
    /// <param name="cancellationToken">Stops the drawing.</param>
    async Task<string?> RenderLeftOutAsync(FrameRequest request, CancellationToken cancellationToken = default)
    {
        await RenderAsync(request, cancellationToken).ConfigureAwait(false);
        return null;
    }
}

/// <summary>Finds the frame renderer a package declares with <see cref="FrameRendererAttribute"/>.</summary>
public static class FrameRenderers
{
    // The package that draws pages, loaded when the run has it (RecordingPackages).
    private static readonly string[] KnownPackages = ["Bruinet.Html.Playwright"];

    /// <summary>The first declared renderer; null when no loaded package declares one.</summary>
    public static IFrameRenderer? Discover()
    {
        RecordingPackages.Load(KnownPackages);
        return AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(assembly => assembly.GetCustomAttributes<FrameRendererAttribute>())
            .OrderBy(attribute => attribute.Order)
            .Select(attribute => (IFrameRenderer)Activator.CreateInstance(attribute.RendererType)!)
            .FirstOrDefault();
    }

    /// <summary>What to do when no renderer is found.</summary>
    public const string HowToGet = "no frame renderer is loaded: reference Bruinet.Html.Playwright from the suite (or put it in BRUINET_RECORDERS) and install its Chromium.";
}

/// <summary>Declares a frame renderer that <see cref="FrameRenderers.Discover"/> finds; it needs a public parameterless constructor.</summary>
/// <param name="rendererType">The renderer's type, an <see cref="IFrameRenderer"/>.</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class FrameRendererAttribute(Type rendererType) : Attribute
{
    /// <summary>The renderer's type.</summary>
    public Type RendererType { get; } = rendererType;

    /// <summary>Which declared renderer wins: lower first.</summary>
    public int Order { get; init; }
}
