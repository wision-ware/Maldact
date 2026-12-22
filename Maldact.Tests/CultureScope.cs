using System.Globalization;

namespace Maldact.Tests;

/// <summary>Switches the current culture until it is disposed.</summary>
internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    /// <summary>Switches the culture.</summary>
    /// <param name="name">Name of the culture, such as <c>cs-CZ</c>, which writes a decimal comma.</param>
    public CultureScope(string name) => CultureInfo.CurrentCulture = new CultureInfo(name);

    /// <inheritdoc />
    public void Dispose() => CultureInfo.CurrentCulture = _previous;
}
