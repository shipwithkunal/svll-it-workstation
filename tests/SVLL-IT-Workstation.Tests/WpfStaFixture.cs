using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Xunit;

namespace SVLL_IT_Workstation.Tests;

[CollectionDefinition("WpfSta", DisableParallelization = true)]
public sealed class WpfStaCollection : ICollectionFixture<WpfStaFixture>
{
}

public sealed class WpfStaFixture
{
    private static readonly object InitLock = new();
    private static Dispatcher? _dispatcher;

    public static void RunOnStaThread(Action action)
    {
        EnsureDispatcher();
        Exception? caught = null;
        _dispatcher!.Invoke(() =>
        {
            try
            {
                if (Application.Current == null)
                {
                    new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                }
                action();
            }
            catch (Exception ex)
            {
                caught = ex;
            }
        });

        if (caught != null)
        {
            throw new Xunit.Sdk.XunitException($"STA WPF test threw exception: {caught}");
        }
    }

    private static void EnsureDispatcher()
    {
        if (_dispatcher != null) return;

        lock (InitLock)
        {
            if (_dispatcher != null) return;
            using var ready = new ManualResetEventSlim(false);
            var thread = new Thread(() =>
            {
                _dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            ready.Wait();
        }
    }
}
