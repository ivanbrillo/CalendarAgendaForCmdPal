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
    private readonly Lock _gate = new();
    private CalendarAgendaCommandsProvider? _provider;

    public CalendarAgendaExtension(ManualResetEvent extensionDisposedEvent)
    {
        _extensionDisposedEvent = extensionDisposedEvent;
    }

    public object? GetProvider(ProviderType providerType)
    {
        if (providerType != ProviderType.Commands)
        {
            return null;
        }

        // Command Palette asks for the provider once each time it connects. If it closed without
        // disposing the extension (it crashed or was ended), this process keeps running and the next
        // Command Palette reuses it. Toolkit versions up to 0.12 stop delivering a change notification
        // at the first subscriber that has gone away, so the items the closed Command Palette was
        // subscribed to (Dock band, "Next: …" subtitle) would never update again in the new one
        // (microsoft/PowerToys#50483). A new provider per connection has only live subscribers.
        lock (_gate)
        {
            _provider?.Dispose();
            _provider = new CalendarAgendaCommandsProvider();
            return _provider;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _provider?.Dispose();
            _provider = null;
        }

        _extensionDisposedEvent.Set();
    }
}
