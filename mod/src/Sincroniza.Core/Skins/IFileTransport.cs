namespace Sincroniza.Core.Skins;

/// <summary>Asks the skins site for one file by its digest.</summary>
public interface IFileTransport
{
    FileResponse Open(string sha256);
}
