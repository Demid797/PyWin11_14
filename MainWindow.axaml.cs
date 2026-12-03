using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace PyWin11;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _clockTimer;
    private bool _darkTheme = true;

    private string BackgroundColor => _darkTheme ? "#171A20" : "#F3F5FA";
    private string PanelColor => _darkTheme ? "#252A33" : "#E5E9F1";
    private string TextColor => _darkTheme ? "#F5F5F5" : "#20242B";
    private string MutedColor => _darkTheme ? "#B9C2CF" : "#454B55";

    // =====================================================
    // ПЕРЕТАСКИВАНИЕ ЯРЛЫКОВ
    // =====================================================

    private Button? _draggedShortcut;
    private Point _dragStart;
    private Point _shortcutStart;
    private bool _shortcutWasDragged;

    private string ShortcutSettingsPath
    {
        get
        {
            string basePath = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData);

            if (string.IsNullOrWhiteSpace(basePath))
            {
                basePath = Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData);
            }

            if (string.IsNullOrWhiteSpace(basePath))
                basePath = Environment.CurrentDirectory;

            return Path.Combine(
                basePath,
                "PyWin11",
                "desktop-shortcuts.json");
        }
    }

    private sealed class ShortcutPosition
    {
        public double X { get; set; }
        public double Y { get; set; }
    }

    public MainWindow()
    {
        InitializeComponent();

        InitializeDesktopShortcuts();

        _clockTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };

        _clockTimer.Tick += (_, _) => UpdateClock();
        _clockTimer.Start();

        UpdateClock();
        ApplyTheme();
    }

    // =====================================================
    // ЯРЛЫКИ РАБОЧЕГО СТОЛА
    // =====================================================

    private void InitializeDesktopShortcuts()
    {
        LoadShortcutPositions();

        WireShortcut(ExplorerShortcut, Explorer_Click);
        WireShortcut(BrowserShortcut, Browser_Click);
        WireShortcut(StoreShortcut, Store_Click);
        WireShortcut(SettingsShortcut, Settings_Click);
        WireShortcut(TerminalShortcut, Terminal_Click);
        WireShortcut(CalculatorShortcut, Calculator_Click);
        WireShortcut(TrashShortcut, Trash_Click);
    }

    private void WireShortcut(Button button, EventHandler<RoutedEventArgs> clickAction)
    {
        button.PointerPressed += Shortcut_PointerPressed;
        button.PointerMoved += Shortcut_PointerMoved;
        button.PointerReleased += Shortcut_PointerReleased;

        button.Click += (s, e) =>
        {
            if (_shortcutWasDragged)
                return;

            clickAction(s, e);
        };
    }

    private void Shortcut_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Button button)
            return;

        if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
            return;

        _draggedShortcut = button;
        _shortcutWasDragged = false;

        _dragStart = e.GetPosition(DesktopIcons);

        _shortcutStart = new Point(
            Canvas.GetLeft(button),
            Canvas.GetTop(button));
    }

    private void Shortcut_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_draggedShortcut == null || sender != _draggedShortcut)
            return;

        if (!e.GetCurrentPoint(DesktopIcons).Properties.IsLeftButtonPressed)
            return;

        Point current = e.GetPosition(DesktopIcons);

        double dx = current.X - _dragStart.X;
        double dy = current.Y - _dragStart.Y;

        if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)
            _shortcutWasDragged = true;

        if (!_shortcutWasDragged)
            return;

        double maxX = Math.Max(
            0,
            DesktopIcons.Bounds.Width - _draggedShortcut.Bounds.Width);

        double maxY = Math.Max(
            0,
            DesktopIcons.Bounds.Height - _draggedShortcut.Bounds.Height);

        Canvas.SetLeft(
            _draggedShortcut,
            Math.Clamp(_shortcutStart.X + dx, 0, maxX));

        Canvas.SetTop(
            _draggedShortcut,
            Math.Clamp(_shortcutStart.Y + dy, 0, maxY));
    }

    private void Shortcut_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_draggedShortcut == null)
            return;

        if (_shortcutWasDragged)
            SaveShortcutPositions();

        _draggedShortcut = null;
    }

    private void SaveShortcutPositions()
    {
        try
        {
            string? directory = Path.GetDirectoryName(ShortcutSettingsPath);

            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var positions = new Dictionary<string, ShortcutPosition>
            {
                ["ExplorerShortcut"] = GetShortcutPosition(ExplorerShortcut),
                ["BrowserShortcut"] = GetShortcutPosition(BrowserShortcut),
                ["StoreShortcut"] = GetShortcutPosition(StoreShortcut),
                ["SettingsShortcut"] = GetShortcutPosition(SettingsShortcut),
                ["TerminalShortcut"] = GetShortcutPosition(TerminalShortcut),
                ["CalculatorShortcut"] = GetShortcutPosition(CalculatorShortcut),
                ["TrashShortcut"] = GetShortcutPosition(TrashShortcut)
            };

            string json = JsonSerializer.Serialize(
                positions,
                new JsonSerializerOptions { WriteIndented = true });

            File.WriteAllText(ShortcutSettingsPath, json);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Ошибка сохранения ярлыков: " + ex.Message);
        }
    }

    private ShortcutPosition GetShortcutPosition(Button button)
    {
        double x = Canvas.GetLeft(button);
        double y = Canvas.GetTop(button);

        return new ShortcutPosition
        {
            X = double.IsNaN(x) ? 0 : x,
            Y = double.IsNaN(y) ? 0 : y
        };
    }

    private void LoadShortcutPositions()
    {
        try
        {
            if (!File.Exists(ShortcutSettingsPath))
                return;

            var positions =
                JsonSerializer.Deserialize<Dictionary<string, ShortcutPosition>>(
                    File.ReadAllText(ShortcutSettingsPath));

            if (positions == null)
                return;

            RestoreShortcutPosition(positions, "ExplorerShortcut", ExplorerShortcut);
            RestoreShortcutPosition(positions, "BrowserShortcut", BrowserShortcut);
            RestoreShortcutPosition(positions, "StoreShortcut", StoreShortcut);
            RestoreShortcutPosition(positions, "SettingsShortcut", SettingsShortcut);
            RestoreShortcutPosition(positions, "TerminalShortcut", TerminalShortcut);
            RestoreShortcutPosition(positions, "CalculatorShortcut", CalculatorShortcut);
            RestoreShortcutPosition(positions, "TrashShortcut", TrashShortcut);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Ошибка загрузки ярлыков: " + ex.Message);
        }
    }

    private void RestoreShortcutPosition(
        Dictionary<string, ShortcutPosition> positions,
        string name,
        Button button)
    {
        if (!positions.TryGetValue(name, out ShortcutPosition? position))
            return;

        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y))
            return;

        Canvas.SetLeft(button, Math.Max(0, position.X));
        Canvas.SetTop(button, Math.Max(0, position.Y));
    }

    // =====================================================
    // ЧАСЫ
    // =====================================================

    private void UpdateClock()
    {
        ClockText.Text = DateTime.Now.ToString("HH:mm");
        DateText.Text = DateTime.Now.ToString("dd.MM.yyyy");
    }

    // =====================================================
    // МЕНЮ ПУСК И ПИТАНИЯ
    // =====================================================

    private void StartButton_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = !StartMenu.IsVisible;
        PowerMenu.IsVisible = false;
    }

    private void PowerMenu_Click(object? sender, RoutedEventArgs e)
    {
        PowerMenu.IsVisible = !PowerMenu.IsVisible;
        StartMenu.IsVisible = false;
    }

    private void Shutdown_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Restart_Click(object? sender, RoutedEventArgs e)
    {
        string? executable = Environment.ProcessPath;

        if (string.IsNullOrWhiteSpace(executable))
        {
            OpenMessage("Перезапуск", "Не удалось определить путь к приложению.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = true
            });

            Close();
        }
        catch (Exception ex)
        {
            OpenMessage("Ошибка перезапуска", ex.Message);
        }
    }

    // =====================================================
    // КОРЗИНА PYWIN
    // =====================================================

    private void Trash_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;
        OpenTrash();
    }

    private void OpenTrash()
    {
        string trashPath = GetTrashPath();

        var pathBox = new TextBox
        {
            Text = trashPath,
            IsReadOnly = true,
            FontSize = 14,
            Background = Brush.Parse(_darkTheme ? "#303541" : "#FFFFFF"),
            Foreground = Brush.Parse(TextColor),
            BorderBrush = Brush.Parse(_darkTheme ? "#353B46" : "#D1D6E0"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 7)
        };

        var status = new TextBlock
        {
            Text = "Загрузка...",
            FontSize = 12,
            Foreground = Brush.Parse(MutedColor),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0)
        };

        var files = new ListBox
        {
            Background = Brush.Parse(BackgroundColor),
            Foreground = Brush.Parse(TextColor),
            BorderThickness = new Thickness(0)
        };

        var restoreButton = new Button { Content = "Восстановить в Домой" };
        var emptyButton = new Button { Content = "Очистить корзину" };
        var refreshButton = new Button { Content = "Обновить" };

        void LoadTrash()
        {
            try
            {
                if (!Directory.Exists(trashPath))
                    Directory.CreateDirectory(trashPath);

                var entries = Directory.GetDirectories(trashPath)
                    .Where(p => !Path.GetFileName(p).StartsWith("."))
                    .Select(p => new FileEntry(p, true))
                    .Concat(Directory.GetFiles(trashPath)
                        .Where(p => !Path.GetFileName(p).StartsWith("."))
                        .Select(p => new FileEntry(p, false)))
                    .OrderByDescending(x => x.IsDirectory)
                    .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                files.ItemsSource = entries;
                status.Text = entries.Count == 0
                    ? "Корзина пуста"
                    : $"{entries.Count} объектов в корзине";
            }
            catch (Exception ex)
            {
                status.Text = "Ошибка: " + ex.Message;
            }
        }

        refreshButton.Click += (_, _) => LoadTrash();

        restoreButton.Click += (_, _) =>
        {
            if (files.SelectedItem is not FileEntry entry)
                return;

            try
            {
                string home = Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile);

                string fileName = Path.GetFileName(entry.FullPath);
                string targetPath = Path.Combine(home, fileName);

                int counter = 1;

                while (File.Exists(targetPath) || Directory.Exists(targetPath))
                {
                    string name = Path.GetFileNameWithoutExtension(fileName);
                    string ext = Path.GetExtension(fileName);
                    targetPath = Path.Combine(home, $"{name} ({counter}){ext}");
                    counter++;
                }

                if (entry.IsDirectory)
                    Directory.Move(entry.FullPath, targetPath);
                else
                    File.Move(entry.FullPath, targetPath);

                LoadTrash();
            }
            catch (Exception ex)
            {
                status.Text = "Ошибка восстановления: " + ex.Message;
            }
        };

        emptyButton.Click += async (_, _) =>
        {
            var confirm = new Window
            {
                Title = "Очистить корзину?",
                Width = 400,
                Height = 180,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Brush.Parse(PanelColor)
            };

            bool confirmed = false;
            var yesButton = new Button { Content = "Да, очистить" };
            var noButton = new Button { Content = "Отмена" };
            yesButton.Click += (_, _) => { confirmed = true; confirm.Close(); };
            noButton.Click += (_, _) => confirm.Close();

            confirm.Content = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Все объекты будут удалены безвозвратно. Продолжить?",
                        Foreground = Brush.Parse(TextColor),
                        TextWrapping = TextWrapping.Wrap
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { noButton, yesButton }
                    }
                }
            };

            await confirm.ShowDialog(this);

            if (!confirmed) return;

            try
            {
                foreach (var file in Directory.GetFiles(trashPath))
                {
                    if (Path.GetFileName(file).StartsWith(".")) continue;
                    try { File.Delete(file); } catch { }
                }

                foreach (var dir in Directory.GetDirectories(trashPath))
                {
                    if (Path.GetFileName(dir).StartsWith(".")) continue;
                    try { Directory.Delete(dir, true); } catch { }
                }

                LoadTrash();
            }
            catch (Exception ex)
            {
                status.Text = "Ошибка очистки: " + ex.Message;
            }
        };

        files.DoubleTapped += (_, _) =>
        {
            if (files.SelectedItem is not FileEntry entry || entry.IsDirectory)
                return;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = entry.FullPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                status.Text = "Не удалось открыть: " + ex.Message;
            }
        };

        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { restoreButton, emptyButton, refreshButton }
        };

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"),
            Margin = new Thickness(18),
            RowSpacing = 12,
            Children = { pathBox, files, toolbar, status }
        };

        Grid.SetRow(files, 1);
        Grid.SetRow(toolbar, 2);
        Grid.SetRow(status, 3);

        CreateWindow("Корзина", 820, 560, root).Show(this);
        LoadTrash();
    }

    private static string GetTrashPath()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsMacOS())
            return Path.Combine(home, ".Trash");

        if (OperatingSystem.IsLinux())
            return Path.Combine(home, ".local", "share", "Trash", "files");

        return Path.Combine(home, "$Recycle.Bin");
    }

    // =====================================================
    // ПРОВОДНИК PYWIN FINDER
    // =====================================================

    private void Explorer_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;
        OpenExplorer();
    }

    private void OpenExplorer()
    {
        string homePath = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile);

        if (string.IsNullOrWhiteSpace(homePath) || !Directory.Exists(homePath))
            homePath = Environment.CurrentDirectory;

        string desktopPath = Environment.GetFolderPath(
            Environment.SpecialFolder.DesktopDirectory);

        string documentsPath = Environment.GetFolderPath(
            Environment.SpecialFolder.MyDocuments);

        string downloadsPath = Path.Combine(homePath, "Downloads");

        string currentPath = homePath;

        var backHistory = new Stack<string>();
        var forwardHistory = new Stack<string>();

        IBrush contentBrush = Brush.Parse(BackgroundColor);
        IBrush panelBrush = Brush.Parse(_darkTheme ? "#20242C" : "#E8EBF2");
        IBrush textBrush = Brush.Parse(TextColor);
        IBrush mutedBrush = Brush.Parse(MutedColor);
        IBrush borderBrush = Brush.Parse(_darkTheme ? "#353B46" : "#D1D6E0");

        var pathBox = new TextBox
        {
            Text = currentPath,
            PlaceholderText = "Путь к папке",
            FontSize = 14,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brush.Parse(_darkTheme ? "#303541" : "#FFFFFF"),
            Foreground = textBrush,
            BorderBrush = borderBrush,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 7)
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск в этой папке",
            FontSize = 14,
            Width = 210,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brush.Parse(_darkTheme ? "#303541" : "#FFFFFF"),
            Foreground = textBrush,
            BorderBrush = borderBrush,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 7)
        };

        var title = new TextBlock
        {
            Text = "Домой",
            FontSize = 25,
            FontWeight = FontWeight.SemiBold,
            Foreground = textBrush
        };

        var subtitle = new TextBlock
        {
            Text = currentPath,
            FontSize = 12,
            Foreground = mutedBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var status = new TextBlock
        {
            Text = "Готово",
            FontSize = 12,
            Foreground = mutedBrush,
            VerticalAlignment = VerticalAlignment.Center
        };

        var files = new ListBox
        {
            Background = contentBrush,
            Foreground = textBrush,
            BorderThickness = new Thickness(0)
        };

        var backButton = new Button
        {
            Content = "‹",
            FontSize = 25,
            Width = 42,
            Height = 40,
            Padding = new Thickness(0),
            Background = panelBrush,
            Foreground = textBrush,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8)
        };

        var forwardButton = new Button
        {
            Content = "›",
            FontSize = 25,
            Width = 42,
            Height = 40,
            Padding = new Thickness(0),
            Background = panelBrush,
            Foreground = textBrush,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            IsEnabled = false
        };

        var homeButton = new Button
        {
            Content = "⌂",
            FontSize = 20,
            Width = 42,
            Height = 40,
            Padding = new Thickness(0),
            Background = panelBrush,
            Foreground = textBrush,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8)
        };

        void UpdateHistoryButtons()
        {
            backButton.IsEnabled = backHistory.Count > 0;
            forwardButton.IsEnabled = forwardHistory.Count > 0;
        }

        void LoadDirectory(string path, bool saveHistory = true)
        {
            try
            {
                path = Path.GetFullPath(path);

                if (!Directory.Exists(path))
                {
                    status.Text = "Папка не найдена";
                    return;
                }

                if (saveHistory && path != currentPath)
                {
                    backHistory.Push(currentPath);
                    forwardHistory.Clear();
                }

                currentPath = path;
                pathBox.Text = path;
                subtitle.Text = path;

                string folderName = Directory.GetParent(path)?.Name ?? path;

                if (path == homePath)
                    folderName = "Домой";

                title.Text = folderName;

                string filter = searchBox.Text?.Trim() ?? "";

                var entries = new List<FileEntry>();

                try
                {
                    foreach (string directory in Directory.GetDirectories(path))
                    {
                        string name = Path.GetFileName(directory);

                        if (string.IsNullOrEmpty(filter) ||
                            name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                        {
                            entries.Add(new FileEntry(directory, true));
                        }
                    }
                }
                catch
                {
                }

                try
                {
                    foreach (string file in Directory.GetFiles(path))
                    {
                        string name = Path.GetFileName(file);

                        if (string.IsNullOrEmpty(filter) ||
                            name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                        {
                            entries.Add(new FileEntry(file, false));
                        }
                    }
                }
                catch
                {
                }

                entries = entries
                    .OrderByDescending(x => x.IsDirectory)
                    .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                files.ItemsSource = entries;

                status.Text = $"{entries.Count} элементов";
                UpdateHistoryButtons();
            }
            catch (Exception ex)
            {
                status.Text = "Ошибка: " + ex.Message;
            }
        }

        void NavigateTo(string path)
        {
            LoadDirectory(path);
        }

        void GoBack()
        {
            if (backHistory.Count == 0)
                return;

            forwardHistory.Push(currentPath);

            string previous = backHistory.Pop();
            LoadDirectory(previous, false);
        }

        void GoForward()
        {
            if (forwardHistory.Count == 0)
                return;

            backHistory.Push(currentPath);

            string next = forwardHistory.Pop();
            LoadDirectory(next, false);
        }

        Button CreateSidebarButton(string caption, string path)
        {
            var button = new Button
            {
                Content = caption,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                Foreground = textBrush,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12, 10),
                CornerRadius = new CornerRadius(7),
                FontSize = 14
            };

            button.Click += (_, _) =>
            {
                if (Directory.Exists(path))
                    NavigateTo(path);
                else
                    status.Text = "Папка не найдена";
            };

            return button;
        }

        var sidebar = new StackPanel
        {
            Spacing = 5,
            Margin = new Thickness(12, 18)
        };

        sidebar.Children.Add(new TextBlock
        {
            Text = "ИЗБРАННОЕ",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = mutedBrush,
            Margin = new Thickness(12, 0, 0, 8)
        });

        sidebar.Children.Add(CreateSidebarButton("⌂   Домой", homePath));

        if (Directory.Exists(desktopPath))
            sidebar.Children.Add(CreateSidebarButton("▦   Рабочий стол", desktopPath));

        if (Directory.Exists(documentsPath))
            sidebar.Children.Add(CreateSidebarButton("▤   Документы", documentsPath));

        if (Directory.Exists(downloadsPath))
            sidebar.Children.Add(CreateSidebarButton("↓   Загрузки", downloadsPath));

        sidebar.Children.Add(new TextBlock
        {
            Text = "РАСПОЛОЖЕНИЯ",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = mutedBrush,
            Margin = new Thickness(12, 22, 0, 8)
        });

        sidebar.Children.Add(CreateSidebarButton("⌂   Домашняя папка", homePath));

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,Auto"),
            ColumnSpacing = 8,
            Margin = new Thickness(18, 14, 18, 10)
        };

        Grid.SetColumn(backButton, 0);
        Grid.SetColumn(forwardButton, 1);
        Grid.SetColumn(homeButton, 2);
        Grid.SetColumn(pathBox, 3);
        Grid.SetColumn(searchBox, 4);

        toolbar.Children.Add(backButton);
        toolbar.Children.Add(forwardButton);
        toolbar.Children.Add(homeButton);
        toolbar.Children.Add(pathBox);
        toolbar.Children.Add(searchBox);

        backButton.Click += (_, _) => GoBack();
        forwardButton.Click += (_, _) => GoForward();
        homeButton.Click += (_, _) => NavigateTo(homePath);

        pathBox.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                if (!string.IsNullOrWhiteSpace(pathBox.Text))
                    NavigateTo(pathBox.Text);

                args.Handled = true;
            }
        };

        searchBox.TextChanged += (_, _) =>
        {
            LoadDirectory(currentPath, false);
        };

        files.DoubleTapped += (_, _) =>
        {
            if (files.SelectedItem is not FileEntry entry)
                return;

            if (entry.IsDirectory)
            {
                NavigateTo(entry.FullPath);
            }
            else
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = entry.FullPath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    status.Text = "Не удалось открыть файл: " + ex.Message;
                }
            }
        };

        var heading = new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(20, 12, 20, 12),
            Children = { title, subtitle }
        };

        var mainContent = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Background = contentBrush,
            Children = { heading, files, status }
        };

        Grid.SetRow(files, 1);
        Grid.SetRow(status, 2);

        status.Margin = new Thickness(20, 8, 20, 10);

        var sidebarBorder = new Border
        {
            Background = panelBrush,
            Child = sidebar
        };

        var mainPanel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children = { toolbar, mainContent }
        };

        Grid.SetRow(mainContent, 1);

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("210,*"),
            Background = contentBrush,
            Children = { sidebarBorder, mainPanel }
        };

        Grid.SetColumn(mainPanel, 1);

        var window = new Window
        {
            Title = "PyWin Finder",
            Width = 1050,
            Height = 680,
            MinWidth = 700,
            MinHeight = 450,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = contentBrush,
            Content = root
        };

        window.Show(this);
        LoadDirectory(currentPath, false);
    }

    private sealed class FileEntry
    {
        public string FullPath { get; }
        public bool IsDirectory { get; }
        public string Name { get; }

        public FileEntry(string path, bool isDirectory)
        {
            FullPath = path;
            IsDirectory = isDirectory;

            string name = Path.GetFileName(path);

            if (string.IsNullOrEmpty(name))
                name = path;

            Name = name;
        }

        public override string ToString()
        {
            return IsDirectory
                ? $"▰    {Name}"
                : $"▤    {Name}";
        }
    }

    // =====================================================
    // КАЛЬКУЛЯТОР
    // =====================================================

    private void Calculator_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;

        var display = new TextBlock
        {
            Text = "0",
            FontSize = 46,
            TextAlignment = TextAlignment.Right,
            Foreground = Brush.Parse("#FFFFFF"),
            FontWeight = FontWeight.Light,
            Margin = new Thickness(15, 15, 15, 25),
            VerticalAlignment = VerticalAlignment.Bottom
        };

        var grid = new UniformGrid
        {
            Rows = 6,
            Columns = 4,
            Margin = new Thickness(6, 0, 6, 6)
        };

        string[] keys =
        {
            "%", "CE", "C", "⌫",
            "7", "8", "9", "÷",
            "4", "5", "6", "×",
            "1", "2", "3", "−",
            "±", "0", ".", "+",
            "√", "x²", "1/x", "="
        };

        string expression = "0";

        foreach (string key in keys)
        {
            bool isOperator = new[] { "÷", "×", "−", "+" }.Contains(key);
            bool isEquals = key == "=";

            bool isUtility = new[]
            {
                "%", "CE", "C", "⌫", "±", "√", "x²", "1/x"
            }.Contains(key);

            string bg = isEquals
                ? "#2469A8"
                : (isOperator || isUtility) ? "#323232" : "#3B3B3B";

            var button = new Button
            {
                Content = key,
                FontSize = key.Length > 1 ? 16 : 20,
                FontWeight = isOperator || isEquals
                    ? FontWeight.SemiBold
                    : FontWeight.Normal,
                Background = Brush.Parse(bg),
                Foreground = Brush.Parse("#FFFFFF"),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(3),
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };

            button.PointerEntered += (s, _) =>
            {
                if (s is Button b)
                {
                    if (isEquals)
                        b.Background = Brush.Parse("#397DBB");
                    else if (isOperator || isUtility)
                        b.Background = Brush.Parse("#3B3B3B");
                    else
                        b.Background = Brush.Parse("#454545");
                }
            };

            button.PointerExited += (s, _) =>
            {
                if (s is Button b)
                    b.Background = Brush.Parse(bg);
            };

            button.Click += (_, _) =>
            {
                if (key is "C" or "CE")
                {
                    expression = "0";
                    display.Text = expression;
                    return;
                }

                if (key == "⌫")
                {
                    expression = expression.Length > 1
                        ? expression[..^1]
                        : "0";

                    display.Text = expression;
                    return;
                }

                if (key == "=")
                {
                    try
                    {
                        string normalized = expression
                            .Replace("×", "*")
                            .Replace("÷", "/")
                            .Replace("−", "-");

                        var result = new DataTable().Compute(normalized, null);

                        expression = Convert.ToString(
                            result,
                            CultureInfo.InvariantCulture) ?? "0";

                        display.Text = expression;
                    }
                    catch
                    {
                        expression = "0";
                        display.Text = "Ошибка";
                    }

                    return;
                }

                if (key is "√" or "x²" or "1/x" or "±" or "%")
                {
                    if (!double.TryParse(
                        expression,
                        NumberStyles.Any,
                        CultureInfo.InvariantCulture,
                        out double number))
                        return;

                    double value = key switch
                    {
                        "√" => Math.Sqrt(number),
                        "x²" => number * number,
                        "1/x" => 1 / number,
                        "±" => -number,
                        "%" => number / 100,
                        _ => number
                    };

                    expression = value.ToString(CultureInfo.InvariantCulture);
                    display.Text = expression;
                    return;
                }

                if (expression == "0" || display.Text == "Ошибка")
                    expression = key;
                else
                    expression += key;

                display.Text = expression;
            };

            grid.Children.Add(button);
        }

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children = { display, grid }
        };

        Grid.SetRow(grid, 1);

        var window = new Window
        {
            Title = "Калькулятор",
            Width = 360,
            Height = 560,
            MinWidth = 320,
            MinHeight = 500,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse("#202020"),
            Content = root,
            CanResize = false
        };

        window.Show(this);
    }

    // =====================================================
    // ТЕРМИНАЛ
    // =====================================================

    private void Terminal_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;
        OpenTerminal();
    }

    private void OpenTerminal()
    {
        string shell = OperatingSystem.IsWindows()
            ? "cmd.exe"
            : Environment.GetEnvironmentVariable("SHELL") ?? "/bin/sh";

        string shellArgument = OperatingSystem.IsWindows() ? "/Q" : "-i";

        var output = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("monospace"),
            Background = Brush.Parse("#17191C"),
            Foreground = Brush.Parse("#E4E7EB"),
            FontSize = 13
        };

        var input = new TextBox
        {
            PlaceholderText = "Введите команду и нажмите Enter",
            FontFamily = new FontFamily("monospace")
        };

        var status = new TextBlock
        {
            Text = "Команды выполняются от имени текущего пользователя.",
            Foreground = Brush.Parse(MutedColor)
        };

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = shell,
                Arguments = shellArgument,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile)
            },
            EnableRaisingEvents = true
        };

        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data != null)
            {
                Dispatcher.UIThread.Post(() =>
                    output.Text += args.Data + Environment.NewLine);
            }
        };

        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data != null)
            {
                Dispatcher.UIThread.Post(() =>
                    output.Text += args.Data + Environment.NewLine);
            }
        };

        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (Exception ex)
        {
            output.Text = "Не удалось запустить оболочку: " + ex.Message;
        }

        async Task RunCommand()
        {
            string command = input.Text?.Trim() ?? "";

            if (command.Length == 0)
                return;

            input.Text = "";
            output.Text += $"> {command}{Environment.NewLine}";

            try
            {
                await process.StandardInput.WriteLineAsync(command);
                await process.StandardInput.FlushAsync();
            }
            catch (Exception ex)
            {
                output.Text += ex.Message + Environment.NewLine;
            }
        }

        input.KeyDown += async (_, args) =>
        {
            if (args.Key == Key.Enter)
                await RunCommand();
        };

        var sendButton = new Button { Content = "Выполнить" };
        sendButton.Click += async (_, _) => await RunCommand();

        var commandRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Children = { input, sendButton }
        };

        Grid.SetColumn(sendButton, 1);

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto,Auto"),
            Margin = new Thickness(12),
            RowSpacing = 8,
            Children = { output, commandRow, status }
        };

        Grid.SetRow(commandRow, 1);
        Grid.SetRow(status, 2);

        var window = CreateWindow("PyWin Terminal", 850, 550, root);

        window.Closed += (_, _) =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(true);

                process.Dispose();
            }
            catch
            {
            }
        };

        window.Show(this);
    }

    // =====================================================
    // ВСТРОЕННЫЙ БРАУЗЕР PYWIN
    // =====================================================

    private void Browser_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;

        OpenBrowser();
    }

    private void OpenBrowser()
    {
        var browser = new NativeWebView
        {
            Source = new Uri("https://www.google.com"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        var addressBox = new TextBox
        {
            Text = "https://www.google.com",
            PlaceholderText = "Введите адрес сайта или поисковый запрос",
            FontSize = 14,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brush.Parse("#303541"),
            Foreground = Brushes.White,
            BorderBrush = Brush.Parse("#454C5B"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8)
        };

        Button MakeButton(string text)
        {
            return new Button
            {
                Content = text,
                FontSize = 16,
                MinWidth = 42,
                Height = 40,
                Padding = new Thickness(12, 6),
                Background = Brush.Parse("#303541"),
                Foreground = Brushes.White,
                BorderBrush = Brush.Parse("#454C5B"),
                CornerRadius = new CornerRadius(8)
            };
        }

        var backButton = MakeButton("←");
        var forwardButton = MakeButton("→");
        var refreshButton = MakeButton("↻");
        var goButton = MakeButton("Перейти");

        void UpdateNavigation()
        {
            backButton.IsEnabled = browser.CanGoBack;
            forwardButton.IsEnabled = browser.CanGoForward;
        }

        void Navigate()
        {
            string address = addressBox.Text?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(address))
                return;

            if (!address.Contains("://"))
            {
                if (address.Contains(' ') || !address.Contains('.'))
                {
                    address = "https://www.google.com/search?q=" +
                              Uri.EscapeDataString(address);
                }
                else
                {
                    address = "https://" + address;
                }
            }

            if (Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) &&
                (uri.Scheme == Uri.UriSchemeHttp ||
                 uri.Scheme == Uri.UriSchemeHttps))
            {
                browser.Navigate(uri);
                addressBox.Text = uri.ToString();
            }
        }

        backButton.Click += (_, _) =>
        {
            browser.GoBack();
            UpdateNavigation();
        };

        forwardButton.Click += (_, _) =>
        {
            browser.GoForward();
            UpdateNavigation();
        };

        refreshButton.Click += (_, _) => browser.Refresh();
        goButton.Click += (_, _) => Navigate();

        addressBox.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                Navigate();
                args.Handled = true;
            }
        };

        browser.NavigationCompleted += (_, args) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (args.IsSuccess && browser.Source != null)
                    addressBox.Text = browser.Source.ToString();

                UpdateNavigation();
            });
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,Auto"),
            ColumnSpacing = 8,
            Background = Brush.Parse("#222630"),
            Margin = new Thickness(12)
        };

        Grid.SetColumn(backButton, 0);
        Grid.SetColumn(forwardButton, 1);
        Grid.SetColumn(refreshButton, 2);
        Grid.SetColumn(addressBox, 3);
        Grid.SetColumn(goButton, 4);

        toolbar.Children.Add(backButton);
        toolbar.Children.Add(forwardButton);
        toolbar.Children.Add(refreshButton);
        toolbar.Children.Add(addressBox);
        toolbar.Children.Add(goButton);

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Background = Brush.Parse("#171A20"),
            Children = { toolbar, browser }
        };

        Grid.SetRow(browser, 1);

        var window = new Window
        {
            Title = "PyWin Browser",
            Width = 1100,
            Height = 720,
            MinWidth = 650,
            MinHeight = 450,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse("#171A20"),
            Content = root
        };

        window.Show(this);
        UpdateNavigation();
    }

    // =====================================================
    // МАГАЗИН
    // =====================================================

    private void Store_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;

        string message = OperatingSystem.IsLinux()
            ? "Для настоящей установки приложений подключим Flatpak и каталог пакетов."
            : "Установка Linux-приложений через Flatpak будет доступна в Linux-сборке PyWin11.";

        OpenMessage("PyWin Store", message);
    }

    // =====================================================
    // НАСТРОЙКИ
    // =====================================================

    private void Settings_Click(object? sender, RoutedEventArgs e)
    {
        StartMenu.IsVisible = false;
        PowerMenu.IsVisible = false;

        var settingsWindow = new Window
        {
            Title = "Настройки PyWin11",
            Width = 900,
            Height = 650,
            MinWidth = 700,
            MinHeight = 500,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse(BackgroundColor),
            Foreground = Brush.Parse(TextColor)
        };

        var navPanel = new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(16, 24)
        };

        var navTitle = new TextBlock
        {
            Text = "НАСТРОЙКИ",
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse(MutedColor),
            Margin = new Thickness(12, 0, 0, 12)
        };

        var contentArea = new ContentControl
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };

        Button CreateNavButton(string caption, Func<Control> contentFactory)
        {
            var button = new Button
            {
                Content = caption,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                Foreground = Brush.Parse(TextColor),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12, 10),
                CornerRadius = new CornerRadius(7),
                FontSize = 14
            };

            button.Click += (_, _) =>
            {
                foreach (var child in navPanel.Children)
                {
                    if (child is Button b)
                        b.Classes.Remove("active");
                }

                button.Classes.Add("active");
                contentArea.Content = contentFactory();
            };

            return button;
        }

        var systemButton = CreateNavButton("Система", CreateSystemSection);
        var networkButton = CreateNavButton("Сеть и Wi-Fi", CreateNetworkSection);
        var bluetoothButton = CreateNavButton("Bluetooth", CreateBluetoothSection);
        var personalizationButton = CreateNavButton("Персонализация", CreatePersonalizationSection);

        systemButton.Classes.Add("active");

        navPanel.Children.Add(navTitle);
        navPanel.Children.Add(systemButton);
        navPanel.Children.Add(networkButton);
        navPanel.Children.Add(bluetoothButton);
        navPanel.Children.Add(personalizationButton);

        var navBorder = new Border
        {
            Background = Brush.Parse(PanelColor),
            BorderBrush = Brush.Parse(_darkTheme ? "#353B46" : "#D1D6E0"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = navPanel
        };

        var scrollViewer = new ScrollViewer
        {
            Content = contentArea,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        var mainPanel = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children =
            {
                new TextBlock
                {
                    Text = "Настройки",
                    FontSize = 26,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Brush.Parse(TextColor),
                    Margin = new Thickness(28, 24, 28, 16)
                },
                scrollViewer
            }
        };

        Grid.SetRow(scrollViewer, 1);

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("220,*"),
            Children = { navBorder, mainPanel }
        };

        Grid.SetColumn(mainPanel, 1);

        settingsWindow.Content = root;

        contentArea.Content = CreateSystemSection();

        settingsWindow.Show(this);
    }

    private Control CreateSystemSection()
    {
        var panel = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(28, 0, 28, 28)
        };

        void AddRow(string label, string value)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("200,*"),
                Margin = new Thickness(0, 6)
            };

            var labelBlock = new TextBlock
            {
                Text = label,
                Foreground = Brush.Parse(MutedColor),
                FontSize = 14
            };

            var valueBlock = new TextBlock
            {
                Text = value,
                Foreground = Brush.Parse(TextColor),
                FontSize = 14,
                FontWeight = FontWeight.Medium,
                TextWrapping = TextWrapping.Wrap
            };

            Grid.SetColumn(valueBlock, 1);

            row.Children.Add(labelBlock);
            row.Children.Add(valueBlock);

            panel.Children.Add(row);
        }

        AddRow("Имя компьютера", Environment.MachineName);
        AddRow("Операционная система", RuntimeInformation.OSDescription);
        AddRow("Архитектура", RuntimeInformation.OSArchitecture.ToString());
        AddRow("Процессор", $"{Environment.ProcessorCount} логических ядер");

        try
        {
            var memInfo = GC.GetGCMemoryInfo();
            double totalGb = memInfo.TotalAvailableMemoryBytes / (1024.0 * 1024.0 * 1024.0);
            AddRow("Оперативная память", $"{totalGb:F1} ГБ");
        }
        catch
        {
            AddRow("Оперативная память", "Недоступно");
        }

        AddRow("Версия .NET", RuntimeInformation.FrameworkDescription);

        return panel;
    }

    private Control CreateNetworkSection()
    {
        var panel = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(28, 0, 28, 28)
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Сетевые интерфейсы",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse(TextColor),
            Margin = new Thickness(0, 0, 0, 8)
        });

        try
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.OperationalStatus == OperationalStatus.Up)
                .ToList();

            if (interfaces.Count == 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "Активные сетевые интерфейсы не найдены.",
                    Foreground = Brush.Parse(MutedColor)
                });
            }
            else
            {
                foreach (var ni in interfaces)
                {
                    var card = new Border
                    {
                        Background = Brush.Parse(_darkTheme ? "#20242C" : "#F0F2F6"),
                        CornerRadius = new CornerRadius(10),
                        Padding = new Thickness(16),
                        Margin = new Thickness(0, 4)
                    };

                    var cardPanel = new StackPanel { Spacing = 6 };

                    string type = ni.NetworkInterfaceType switch
                    {
                        NetworkInterfaceType.Wireless80211 => "Wi-Fi",
                        NetworkInterfaceType.Ethernet => "Ethernet",
                        _ => ni.NetworkInterfaceType.ToString()
                    };

                    cardPanel.Children.Add(new TextBlock
                    {
                        Text = ni.Name,
                        FontSize = 15,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = Brush.Parse(TextColor)
                    });

                    cardPanel.Children.Add(new TextBlock
                    {
                        Text = $"Тип: {type}",
                        FontSize = 13,
                        Foreground = Brush.Parse(MutedColor)
                    });

                    try
                    {
                        var ipProps = ni.GetIPProperties();
                        var ipv4 = ipProps.UnicastAddresses
                            .FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork);

                        if (ipv4 != null)
                        {
                            cardPanel.Children.Add(new TextBlock
                            {
                                Text = $"IP-адрес: {ipv4.Address}",
                                FontSize = 13,
                                Foreground = Brush.Parse(MutedColor)
                            });
                        }

                        var gateway = ipProps.GatewayAddresses.FirstOrDefault();
                        if (gateway != null)
                        {
                            cardPanel.Children.Add(new TextBlock
                            {
                                Text = $"Шлюз: {gateway.Address}",
                                FontSize = 13,
                                Foreground = Brush.Parse(MutedColor)
                            });
                        }
                    }
                    catch { }

                    card.Child = cardPanel;
                    panel.Children.Add(card);
                }
            }
        }
        catch (Exception ex)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "Ошибка получения сетевой информации: " + ex.Message,
                Foreground = Brushes.OrangeRed
            });
        }

        return panel;
    }

    private Control CreateBluetoothSection()
    {
        var panel = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(28, 0, 28, 28)
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Bluetooth",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse(TextColor),
            Margin = new Thickness(0, 0, 0, 8)
        });

        try
        {
            var btInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.Description.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
                             ni.Name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (btInterfaces.Count > 0)
            {
                foreach (var ni in btInterfaces)
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = $"Адаптер: {ni.Name} ({ni.Description})",
                        Foreground = Brush.Parse(TextColor),
                        FontSize = 14
                    });
                }
            }
            else
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "Bluetooth-адаптеры не обнаружены или неактивны.",
                    Foreground = Brush.Parse(MutedColor),
                    FontSize = 14
                });
            }
        }
        catch (Exception ex)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "Ошибка: " + ex.Message,
                Foreground = Brushes.OrangeRed
            });
        }

        panel.Children.Add(new TextBlock
        {
            Text = "Для полноценного управления Bluetooth-устройствами требуются системные API (например, BlueZ на Linux или IOBluetooth на macOS). В будущих версиях PyWin11 эта функция будет расширена.",
            Foreground = Brush.Parse(MutedColor),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        });

        return panel;
    }

    private Control CreatePersonalizationSection()
    {
        var panel = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(28, 0, 28, 28)
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Персонализация",
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse(TextColor),
            Margin = new Thickness(0, 0, 0, 8)
        });

        var themeSwitch = new CheckBox
        {
            Content = "Тёмная тема",
            IsChecked = _darkTheme,
            FontSize = 16,
            Foreground = Brush.Parse(TextColor)
        };

        themeSwitch.IsCheckedChanged += (_, _) =>
        {
            _darkTheme = themeSwitch.IsChecked == true;
            ApplyTheme();

            if (TopLevel.GetTopLevel(themeSwitch) is Window win)
            {
                win.Background = Brush.Parse(BackgroundColor);
            }
        };

        panel.Children.Add(themeSwitch);

        panel.Children.Add(new TextBlock
        {
            Text = "Дополнительные параметры персонализации появятся в следующих обновлениях.",
            Foreground = Brush.Parse(MutedColor),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0)
        });

        return panel;
    }

    // =====================================================
    // ТЕМА
    // =====================================================

    private void ApplyTheme()
    {
        Desktop.Background = Brush.Parse(BackgroundColor);

        Taskbar.Background = Brush.Parse(
            _darkTheme ? "#222832" : "#E5E9F1");

        Taskbar.BorderBrush = Brush.Parse(
            _darkTheme ? "#3A4350" : "#CCD2DC");

        ClockText.Foreground = Brush.Parse(TextColor);
        DateText.Foreground = Brush.Parse(MutedColor);

        StartMenu.Background = Brush.Parse(PanelColor);
        StartMenu.BorderBrush = Brush.Parse(
            _darkTheme ? "#414B59" : "#D8DCE5");

        PowerMenu.Background = Brush.Parse(PanelColor);
        PowerMenu.BorderBrush = Brush.Parse(
            _darkTheme ? "#414B59" : "#D8DCE5");
    }

    // =====================================================
    // ОБЩИЕ ОКНА
    // =====================================================

    private Window CreateWindow(
        string title,
        double width,
        double height,
        Control content)
    {
        return new Window
        {
            Title = title,
            Width = width,
            Height = height,
            MinWidth = 400,
            MinHeight = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Brush.Parse(BackgroundColor),
            Foreground = Brush.Parse(TextColor),
            Content = content
        };
    }

    private void OpenMessage(string title, string message)
    {
        var root = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 14,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontSize = 22,
                    Foreground = Brush.Parse(TextColor)
                },
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brush.Parse(MutedColor)
                }
            }
        };

        CreateWindow(title, 480, 230, root).Show(this);
    }
}