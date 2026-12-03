
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PyWin11;

public sealed class TrashItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string OriginalPath { get; set; } = "";
    public string StoredPath { get; set; } = "";
    public bool IsDirectory { get; set; }
    public DateTime DeletedAt { get; set; }
}

public static class PyWinTrash
{
    private static readonly string RootPath =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PyWin11",
            "Trash");

    private static readonly string FilesPath =
        Path.Combine(RootPath, "Files");

    private static readonly string IndexPath =
        Path.Combine(RootPath, "trash.json");

    private static readonly object Sync = new();

    private static List<TrashItem> Load()
    {
        lock (Sync)
        {
            Directory.CreateDirectory(FilesPath);

            if (!File.Exists(IndexPath))
                return new List<TrashItem>();

            try
            {
                return JsonSerializer.Deserialize<List<TrashItem>>(
                    File.ReadAllText(IndexPath)) ?? new List<TrashItem>();
            }
            catch
            {
                return new List<TrashItem>();
            }
        }
    }

    private static void Save(List<TrashItem> items)
    {
        lock (Sync)
        {
            Directory.CreateDirectory(RootPath);

            string temporary = IndexPath + ".tmp";

            File.WriteAllText(
                temporary,
                JsonSerializer.Serialize(
                    items,
                    new JsonSerializerOptions { WriteIndented = true }));

            File.Move(temporary, IndexPath, true);
        }
    }

    public static IReadOnlyList<TrashItem> GetItems()
    {
        return Load()
            .OrderByDescending(x => x.DeletedAt)
            .ToList();
    }

    public static void MoveToTrash(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            throw new ArgumentException("Не указан путь.");

        string fullPath = Path.GetFullPath(sourcePath);

        bool isDirectory = Directory.Exists(fullPath);
        bool isFile = File.Exists(fullPath);

        if (!isDirectory && !isFile)
            throw new FileNotFoundException("Файл или папка не найдены.", fullPath);

        string name = Path.GetFileName(fullPath);

        if (string.IsNullOrWhiteSpace(name))
            throw new IOException("Нельзя переместить корневую папку.");

        Directory.CreateDirectory(FilesPath);

        string id = Guid.NewGuid().ToString("N");
        string destination = Path.Combine(FilesPath, id);

        if (isDirectory)
            Directory.Move(fullPath, destination);
        else
            File.Move(fullPath, destination);

        try
        {
            var items = Load();

            items.Add(new TrashItem
            {
                Id = id,
                Name = name,
                OriginalPath = fullPath,
                StoredPath = destination,
                IsDirectory = isDirectory,
                DeletedAt = DateTime.Now
            });

            Save(items);
        }
        catch
        {
            if (isDirectory && Directory.Exists(destination))
                Directory.Move(destination, fullPath);
            else if (File.Exists(destination))
                File.Move(destination, fullPath);

            throw;
        }
    }

    public static void Restore(string id)
    {
        var items = Load();
        var item = items.FirstOrDefault(x => x.Id == id);

        if (item == null)
            throw new FileNotFoundException("Элемент корзины не найден.");

        if (!File.Exists(item.StoredPath) &&
            !Directory.Exists(item.StoredPath))
            throw new FileNotFoundException("Содержимое корзины отсутствует.");

        string? parent = Path.GetDirectoryName(item.OriginalPath);

        if (string.IsNullOrWhiteSpace(parent))
            throw new IOException("Не удалось определить исходную папку.");

        Directory.CreateDirectory(parent);

        string destination = item.OriginalPath;

        if (File.Exists(destination) || Directory.Exists(destination))
        {
            string extension = item.IsDirectory
                ? ""
                : Path.GetExtension(destination);

            string name = Path.GetFileNameWithoutExtension(destination);
            string parentPath = parent;

            int number = 1;

            do
            {
                string candidate = $"{name} (восстановлено {number}){extension}";
                destination = Path.Combine(parentPath, candidate);
                number++;
            }
            while (File.Exists(destination) || Directory.Exists(destination));
        }

        if (item.IsDirectory)
            Directory.Move(item.StoredPath, destination);
        else
            File.Move(item.StoredPath, destination);

        items.Remove(item);
        Save(items);
    }

    public static void DeletePermanently(string id)
    {
        var items = Load();
        var item = items.FirstOrDefault(x => x.Id == id);

        if (item == null)
            throw new FileNotFoundException("Элемент корзины не найден.");

        if (Directory.Exists(item.StoredPath))
            Directory.Delete(item.StoredPath, true);
        else if (File.Exists(item.StoredPath))
            File.Delete(item.StoredPath);

        items.Remove(item);
        Save(items);
    }

    public static void Empty()
    {
        var items = Load();

        foreach (var item in items.ToList())
        {
            if (Directory.Exists(item.StoredPath))
                Directory.Delete(item.StoredPath, true);
            else if (File.Exists(item.StoredPath))
                File.Delete(item.StoredPath);
        }

        Save(new List<TrashItem>());
    }
}
