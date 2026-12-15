using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Mop.Core.DiskAnalysis;

/// <summary>
/// Taramayı dosyaya kaydeder ve geri yükler (WinDirStat'ın kaydet/yükle özelliği): gzip'li JSON.
/// Biçim: {"mop":1,"root":D} ve D = {"n":ad,"x":erişim yok,"f":[[ad,boyut],...],"d":[D,...]}.
/// </summary>
public static class DiskSnapshot
{
    private const int Version = 1;

    public static void Save(DiskNode root, Stream output)
    {
        using var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true);
        using var writer = new Utf8JsonWriter(gzip);
        writer.WriteStartObject();
        writer.WriteNumber("mop", Version);
        writer.WriteString("saved", DateTime.UtcNow);
        writer.WritePropertyName("root");
        // Kökün adı tam yoldur; alt düğümler sadece adlarını taşır.
        WriteNode(writer, root, root.FullPath);
        writer.WriteEndObject();
    }

    private static void WriteNode(Utf8JsonWriter writer, DiskNode node, string name)
    {
        var pending = new Stack<(DiskNode Node, string Name, bool Opened)>();
        pending.Push((node, name, false));
        while (pending.Count > 0)
        {
            var (current, currentName, opened) = pending.Pop();
            if (opened)
            {
                writer.WriteEndArray();
                writer.WriteEndObject();
                continue;
            }
            writer.WriteStartObject();
            writer.WriteString("n", currentName);
            if (current.AccessDenied)
                writer.WriteBoolean("x", true);
            writer.WriteStartArray("f");
            foreach (var file in current.Files)
            {
                writer.WriteStartArray();
                writer.WriteStringValue(file.Name);
                writer.WriteNumberValue(file.Size);
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
            writer.WriteStartArray("d");
            pending.Push((current, currentName, true));
            for (var i = current.Directories.Count - 1; i >= 0; i--)
                pending.Push((current.Directories[i], current.Directories[i].Name, false));
        }
    }

    /// <exception cref="InvalidDataException">Dosya bir MOP taraması değil.</exception>
    public static DiskNode Load(Stream input)
    {
        using var gzip = new GZipStream(input, CompressionMode.Decompress, leaveOpen: true);
        using var buffer = new MemoryStream();
        gzip.CopyTo(buffer);
        var reader = new Utf8JsonReader(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), new JsonReaderOptions { MaxDepth = 4096 });

        DiskNode? root = null;
        var stack = new Stack<DiskNode>();
        string? property = null;
        var version = 0;
        try
        {
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName:
                        property = reader.GetString();
                        break;
                    case JsonTokenType.Number when property == "mop":
                        version = reader.GetInt32();
                        break;
                    case JsonTokenType.StartObject when property == "root" && stack.Count == 0 && root is null:
                        stack.Push(root = new DiskNode(ReadName(ref reader), null));
                        break;
                    case JsonTokenType.StartObject when stack.Count > 0:
                        var child = new DiskNode(ReadName(ref reader), stack.Peek());
                        stack.Peek().Directories.Add(child);
                        stack.Push(child);
                        break;
                    case JsonTokenType.True when property == "x":
                        stack.Peek().AccessDenied = true;
                        break;
                    case JsonTokenType.StartArray when property == "f":
                        stack.Peek().Files = ReadFiles(ref reader);
                        break;
                    case JsonTokenType.EndObject when stack.Count > 0:
                        stack.Pop();
                        break;
                }
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Not a MOP scan file.", ex);
        }
        if (version != Version || root is null)
            throw new InvalidDataException("Not a MOP scan file.");
        root.Aggregate();
        return root;
    }

    /// <summary>Alt düğümün ilk özelliği her zaman "n"dir.</summary>
    private static string ReadName(ref Utf8JsonReader reader)
    {
        if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName || reader.GetString() != "n" || !reader.Read())
            throw new JsonException("Node without a name.");
        return reader.GetString()!;
    }

    private static DiskFile[] ReadFiles(ref Utf8JsonReader reader)
    {
        var files = new List<DiskFile>();
        while (reader.Read() && reader.TokenType == JsonTokenType.StartArray)
        {
            reader.Read();
            var name = reader.GetString()!;
            reader.Read();
            var size = reader.GetInt64();
            reader.Read(); // EndArray
            files.Add(new DiskFile(name, size));
        }
        return [.. files];
    }
}
