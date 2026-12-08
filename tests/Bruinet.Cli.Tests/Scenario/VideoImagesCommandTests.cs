using Bruinet.Cli.Video;
using Bruinet.Narrator;

namespace Bruinet.Cli.Tests.Scenario;

// bruinet video images: the pictures a script Generates, made once by a model; nothing here reaches a service.
public sealed class VideoImagesCommandTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bruinet-images-tests-").FullName;

    public VideoImagesCommandTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, ".git"));
        File.WriteAllText(Path.Combine(_root, "v.video.md"), """
            # Video: V

            ## Slide: A gate

            | Field | Value |
            | --- | --- |
            | Layout | Image |
            | Generate | A gate between two buildings |

            Two apps, one gate.
            """);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task A_picture_to_make_is_listed_made_once_and_not_asked_again()
    {
        var asked = 0;
        var secrets = (string name) => name switch
        {
            ImageSecrets.EndpointVariable => "https://example.openai.azure.com",
            ImageSecrets.DeploymentVariable => "gpt-image-2.5-flare",
            ImageSecrets.KeyVariable => "k",
            _ => null,
        };

        var (listed, listOut, _) = await Run(list: true, secrets, () => asked++);
        var (made, madeOut, _) = await Run(list: false, secrets, () => asked++);
        var (again, againOut, _) = await Run(list: false, secrets, () => asked++);

        Assert.Equal((0, 0, 0), (listed, made, again));
        Assert.Contains("to make  images", listOut, StringComparison.Ordinal);
        Assert.Contains("1 pictures, 1 to make.", listOut, StringComparison.Ordinal);
        Assert.Contains("Asking gpt-image-2.5-flare for 1 pictures of 1536x1024", madeOut, StringComparison.Ordinal);
        Assert.Contains("1 pictures, 0 to make.", againOut, StringComparison.Ordinal);
        Assert.Equal(1, asked);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, BddSlideImages.FolderName), "*.png"));
    }

    [Fact]
    public async Task With_no_model_set_up_it_says_where_it_looked()
    {
        var (exit, _, errors) = await Run(list: false, _ => null, () => { });

        Assert.Equal(1, exit);
        Assert.Contains("no image model is set up", errors, StringComparison.Ordinal);
    }

    private async Task<(int Exit, string Output, string Errors)> Run(bool list, Func<string, string?> read, Action asked)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        var exit = await VideoCommands.ImagesAsync(new CliIo(TextReader.Null, output, errors, _root, Interactive: false), Path.Combine(_root, "v.video.md"), list, _ => new Model(asked), read, CancellationToken.None);
        return (exit, output.ToString(), errors.ToString());
    }

    private sealed class Model(Action asked) : IImageModel
    {
        public Task<byte[]> MakeAsync(string prompt, byte[]? from, CancellationToken cancellationToken = default)
        {
            asked();
            return Task.FromResult<byte[]>([1, 2, 3]);
        }
    }
}
