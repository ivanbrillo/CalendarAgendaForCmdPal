// Based on the Command Palette extension template (MIT, Microsoft Corporation).

using System;
using System.Threading;
using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer.CsWinRT;

namespace CalendarAgenda;

public static class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "-RegisterProcessAsComServer")
        {
            global::Shmuelie.WinRTServer.ComServer server = new();

            using ManualResetEvent extensionDisposedEvent = new(false);

            // One extension instance, handed to Command Palette every time it asks.
            CalendarAgendaExtension extensionInstance = new(extensionDisposedEvent);
            server.RegisterClass<CalendarAgendaExtension, IExtension>(() => extensionInstance);
            server.Start();

            // Wait until Command Palette disposes the extension, then exit.
            extensionDisposedEvent.WaitOne();
            server.Stop();
            server.UnsafeDispose();
        }
        else
        {
            Console.WriteLine("This is a Command Palette extension; it is started by Command Palette.");
        }
    }
}
