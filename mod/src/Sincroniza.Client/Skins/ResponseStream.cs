using System.IO;
using System.Net;

namespace Sincroniza.Client.Skins;

/// <summary>The body of a response that closes the response with it, so the connection goes back to the pool.</summary>
internal sealed class ResponseStream : Stream
{
    private readonly HttpWebResponse _response;
    private readonly Stream _body;

    public ResponseStream(HttpWebResponse response)
    {
        _response = response;
        _body = response.GetResponseStream();
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new System.NotSupportedException();
    public override long Position { get => throw new System.NotSupportedException(); set => throw new System.NotSupportedException(); }
    public override int Read(byte[] buffer, int offset, int count) => _body.Read(buffer, offset, count);
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new System.NotSupportedException();
    public override void SetLength(long value) => throw new System.NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new System.NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _body.Dispose();
            _response.Close();
        }
        base.Dispose(disposing);
    }
}
