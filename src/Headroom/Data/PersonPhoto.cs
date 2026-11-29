namespace Headroom.Data;

// The Entra ID profile photo of a Person. Only an import sets or removes it. A table of its own, so People queries do not load the bytes.
public class PersonPhoto
{
    public Guid PersonId { get; set; }

    public byte[] Bytes { get; set; } = [];

    public string ContentType { get; set; } = "";
}
