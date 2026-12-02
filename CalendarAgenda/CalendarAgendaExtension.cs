// Based on the Command Palette extension template (MIT, Microsoft Corporation).

using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.CommandPalette.Extensions;

namespace CalendarAgenda;

// Must match the CLSID in Package.appxmanifest (com:Class Id and CreateInstance ClassId).
[Guid("90651184-6FFD-4850-8EE6-2580CD245B81")]
public sealed partial class CalendarAgendaExtension : IExtension, IDisposable
{
    private readonly ManualResetEvent _extensionDisposedEvent;

    private readonly CalendarAgendaCommandsProvider _provider = new();

    public CalendarAgendaExtension(ManualResetEvent extensionDisposedEvent)
    {
        _extensionDisposedEvent = extensionDisposedEvent;
    }

    public object? GetProvider(ProviderType providerType)
    {
        return providerType switch
        {
            ProviderType.Commands => _provider,
            _ => null,
        };
    }

    public void Dispose()
    {
        _provider.Dispose();
        _extensionDisposedEvent.Set();
    }
}
