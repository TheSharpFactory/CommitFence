using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace CF.Tests;

/// <summary>
/// An answer whose connection is lost after a few bytes, as HttpClient reports it (an IOException).
/// </summary>
internal sealed class DroppedContent : HttpContent
{
    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
    {
        await stream.WriteAsync(Encoding.UTF8.GetBytes("{\"tag_"));
        throw new IOException("The response ended prematurely.");
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}