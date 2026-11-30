using Library.Domain.Common;

namespace Library.Domain.Catalog;

public sealed class Publisher : Entity
{
    public Publisher(string name)
    {
        Rename(name);
    }

    public string Name { get; private set; } = string.Empty;

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
