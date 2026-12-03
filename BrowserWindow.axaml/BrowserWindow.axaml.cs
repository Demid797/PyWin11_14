
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace PyWin11;

public partial class BrowserWindow : Window
{
    public BrowserWindow()
    {
        InitializeComponent();

        Browser.NavigationCompleted += (_, e) =>
        {
            if (e.IsSuccess && Browser.Source != null)
                AddressBox.Text = Browser.Source.ToString();

            UpdateNavigationButtons();
        };

        UpdateNavigationButtons();
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void Go_Click(object? sender, RoutedEventArgs e)
    {
        Navigate();
    }

    private void Address_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            Navigate();
    }

    private void Navigate()
    {
        string address = AddressBox.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(address))
            return;

        if (!address.Contains("://"))
        {
            if (address.Contains(' ') || !address.Contains('.'))
                address = "https://www.google.com/search?q=" +
                          Uri.EscapeDataString(address);
            else
                address = "https://" + address;
        }

        if (Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps))
        {
            Browser.Source = uri;
        }
    }

    private void Back_Click(object? sender, RoutedEventArgs e)
    {
        if (Browser.CanGoBack)
            Browser.GoBack();

        UpdateNavigationButtons();
    }

    private void Forward_Click(object? sender, RoutedEventArgs e)
    {
        if (Browser.CanGoForward)
            Browser.GoForward();

        UpdateNavigationButtons();
    }

    private void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        if (Browser.Source != null)
            Browser.Source = new Uri(Browser.Source.ToString());
    }

    private void UpdateNavigationButtons()
    {
        BackButton.IsEnabled = Browser.CanGoBack;
        ForwardButton.IsEnabled = Browser.CanGoForward;
    }
}
