using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CF.Tests;

/// <summary>
/// A release feed in a folder: the answer GitHub would give, the downloads, the list of their hashes and its signature are
/// files, and requests to the feed's address are answered from them without any network. It records what was asked.
/// </summary>
internal sealed class LocalFeed : HttpMessageHandler
{
    public static string Address { get; } = "http://127.0.0.1:8123/";

    private readonly Lock _syncRoot = new Lock();

    public LocalFeed(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
    }

    public string Folder { get; }

    public static Uri FeedUri
    {
        get { return new Uri(Address + "latest.json"); }
    }

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public bool ThrowNetworkError { get; set; }

    public List<string> Requests { get; } = new List<string>();

    public List<string> UserAgents { get; } = new List<string>();

    /// <summary>
    /// The answer to this address starts, then the connection drops while it is read.
    /// </summary>
    public string DropWhileReading { get; set; }

    /// <summary>
    /// The answer to this address never comes; only the request's cancellation ends the wait.
    /// </summary>
    public string HangOn { get; set; }

    public void Write(string name, string text)
    {
        File.WriteAllText(Path.Combine(Folder, name), text);
    }

    public void Write(string name, byte[] bytes)
    {
        File.WriteAllBytes(Path.Combine(Folder, name), bytes);
    }

    public byte[] Read(string name)
    {
        return File.ReadAllBytes(Path.Combine(Folder, name));
    }

    public HttpClient CreateClient()
    {
        return new HttpClient(this);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri.ToString();

        lock(_syncRoot)
        {
            Requests.Add(uri);
            UserAgents.Add(request.Headers.UserAgent.ToString());
        }

        if(ThrowNetworkError)
            throw new HttpRequestException("No such host is known.");

        if(string.Equals(uri, HangOn, StringComparison.Ordinal))
            await Task.Delay(Timeout.Infinite, cancellationToken);

        if(Status != HttpStatusCode.OK)
            return new HttpResponseMessage(Status) { ReasonPhrase = Status.ToString() };

        if(string.Equals(uri, DropWhileReading, StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new DroppedContent() };

        if(!uri.StartsWith(Address, StringComparison.Ordinal))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        var path = Path.Combine(Folder, uri.AsSpan().Slice(Address.Length).ToString());

        if(!File.Exists(path))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(await File.ReadAllBytesAsync(path, cancellationToken)) };
    }
}