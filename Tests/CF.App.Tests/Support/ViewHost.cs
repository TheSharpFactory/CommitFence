using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace CF.App.Tests.Support;

/// <summary>
/// A window, headless, that holds one view (or the real main window) and takes keys the way the keyboard gives them. Nothing
/// is shown on the screen, and nothing waits on the clock: the interface does its queued work when the test asks.
/// </summary>
internal sealed class ViewHost : IDisposable
{
    public ViewHost(Window window)
    {
        Window = window;
        Window.Show();
        Pump();
    }

    public ViewHost(Control content, double width, double height)
        : this(new Window { Content = content, Width = width, Height = height })
    {
    }

    public Window Window { get; }

    /// <summary>
    /// Runs the queued work of the interface: jobs, layout and a frame, until nothing is left that it posted by itself.
    /// </summary>
    public void Pump()
    {
        for(var i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Presses a key with the modifiers held and lets it go again, then runs the work the key queued.
    /// </summary>
    public void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        Window.KeyPressQwerty(key, modifiers);
        Window.KeyReleaseQwerty(key, modifiers);
        Pump();
    }

    /// <summary>
    /// Types the text into the window as the keyboard gives it, then runs the work it queued.
    /// </summary>
    public void Type(string text)
    {
        Window.KeyTextInput(text);
        Pump();
    }

    /// <summary>
    /// Finds the first control of the type, in the order of the visual tree, that the test accepts.
    /// </summary>
    public T Find<T>(Func<T, bool> test)
        where T : Visual
    {
        foreach(var visual in Window.GetVisualDescendants())
        {
            if(visual is T candidate && test(candidate))
                return candidate;
        }

        return null;
    }

    /// <summary>
    /// Finds every control of the type, in the order of the visual tree, that the test accepts.
    /// </summary>
    public IReadOnlyList<T> FindAll<T>(Func<T, bool> test)
        where T : Visual
    {
        var found = new List<T>();

        foreach(var visual in Window.GetVisualDescendants())
        {
            if(visual is T candidate && test(candidate))
                found.Add(candidate);
        }

        return found;
    }

    /// <summary>
    /// Takes the focus off whatever has it.
    /// </summary>
    public void ClearFocus()
    {
        var manager = Window.FocusManager;

        if(manager != null)
            manager.Focus(null);
    }

    /// <summary>
    /// Finds the first scroll viewer inside a visual, in the order of the visual tree.
    /// </summary>
    /// <param name="within">The visual to look inside.</param>
    /// <returns>The first scroll viewer, or null when there is none.</returns>
    public static ScrollViewer FirstScrollViewerIn(Visual within)
    {
        foreach(var visual in within.GetVisualDescendants())
        {
            if(visual is ScrollViewer scroller)
                return scroller;
        }

        return null;
    }

    /// <summary>
    /// Tells whether the focused element is the visual or lies inside it.
    /// </summary>
    public bool HasFocusWithin(Visual visual)
    {
        var manager = Window.FocusManager;

        if(manager == null)
            return false;

        if(manager.GetFocusedElement() is Visual focused)
            return ReferenceEquals(focused, visual) || focused.GetVisualAncestors().Contains(visual);

        return false;
    }

    /// <summary>
    /// Saves what the window shows as a picture, in the folder, under the name.
    /// </summary>
    public void Save(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        Pump();

        // the first frame taken after a change can be the one before it, so it is taken and let go
        var first = Window.CaptureRenderedFrame();

        if(first != null)
            first.Dispose();

        Pump();

        using(var frame = RenderedFrame())
        {
            frame.Save(Path.Combine(folder, name), PngBitmapEncoderOptions.Default);
        }
    }

    public void Dispose()
    {
        Window.Close();
    }

    private WriteableBitmap RenderedFrame()
    {
        var frame = Window.CaptureRenderedFrame();

        if(frame == null)
            throw new InvalidOperationException("no frame was drawn");

        return frame;
    }
}