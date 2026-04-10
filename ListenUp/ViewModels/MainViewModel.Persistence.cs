using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using ListenUp.Persistence;

namespace ListenUp.ViewModels;

public partial class MainViewModel
{
    private readonly RecentMediaRepository _recentMediaRepository = new();

    public ObservableCollection<RecentMediaItemVm> RecentMediaItems { get; } = new();

    private void BootstrapPersistedState()
    {
        RefreshRecentMediaMenu();
    }

    private void RefreshRecentMediaMenu()
    {
        try
        {
            RecentMediaItems.Clear();
            foreach (var path in _recentMediaRepository.LoadRecentPaths())
            {
                var name = Path.GetFileName(path);
                var label = name.Length > 48 ? name[..45] + "…" : name;
                RecentMediaItems.Add(new RecentMediaItemVm(path, label));
            }
        }
        catch
        {
            // ignore
        }
    }

    private void TouchRecentMedia(string path)
    {
        try
        {
            _recentMediaRepository.Touch(path);
            RefreshRecentMediaMenu();
        }
        catch
        {
            // ignore
        }
    }

    [RelayCommand]
    private void OpenRecentMedia(RecentMediaItemVm? item)
    {
        if (item == null)
            return;

        string full;
        try
        {
            full = Path.GetFullPath(item.FullPath);
        }
        catch
        {
            full = item.FullPath;
        }

        if (!File.Exists(full))
        {
            MessageBox.Show(
                "该文件已不存在，已从最近列表中移除。",
                "ListenUp",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            try
            {
                _recentMediaRepository.Remove(full);
            }
            catch
            {
                // ignore
            }

            RefreshRecentMediaMenu();
            return;
        }

        LoadMediaFromPath(full);
    }

    [RelayCommand]
    private void OpenAppDataFolder()
    {
        try
        {
            Directory.CreateDirectory(AppDataPaths.DataDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = AppDataPaths.DataDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"无法打开文件夹：{ex.Message}",
                "ListenUp",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void ShowDataStorageInfo()
    {
        MessageBox.Show(
            $"本地数据目录：{AppDataPaths.DataDirectory}{Environment.NewLine}{Environment.NewLine}" +
            "listenup.db 包含：最近打开的媒体路径。练习阶段仅在本次运行有效。",
            "ListenUp · 数据存储",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
