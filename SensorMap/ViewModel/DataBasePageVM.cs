using CommunityToolkit.Mvvm.Input;
using HandyControl.Controls;
using HandyControl.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NLog.Config;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.EF;
using SensorMap.Interfaces;
using SensorMap.Logging;
using SensorMap.Model;
using SensorMap.Properties;
using SensorMap.Services;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Shapes;
using Path = System.IO.Path;
namespace SensorMap.ViewModel
{
    public class DataBasePageVM : ReactiveObject, IActivatableViewModel
    {
        private string _dbName = string.Empty;
        private string _dbPath = string.Empty;
        private readonly IDataBaseProvider _dbProvider;
        private readonly IDbCheckService _dbCheckService;
        private readonly IDataService _data;
        
        private string _userDbPath = string.Empty;
        

        public IDbCheckService Check => _dbCheckService;
        

        public string DbName
        {
            get { return _dbName; }
            set { this.RaiseAndSetIfChanged(ref _dbName, value); }
        }
        public string DbPath
        {
            get { return _dbPath; }
            set { this.RaiseAndSetIfChanged(ref _dbPath, value); }
        }
        
        public ViewModelActivator Activator { get; } = new ViewModelActivator();
        public DataBasePageVM(IDataBaseProvider dbProvider, IDataService data,IDbCheckService check)
        {
            _dbCheckService = check;
            _dbProvider = dbProvider;
            _data = data;
            DbPath = AppPaths.GetDbPath();
            DbName = AppPaths.GetDbName();
            
            ChangeDataBase = new RelayCommand(async() =>
            {
                OpenFileDialog fileBrowser = new OpenFileDialog();
                fileBrowser.Multiselect = false;
                fileBrowser.Filter = "База Данных (*.db)|*.db|Sqlite (*.sqlite)|*.sqlite";
                fileBrowser.ShowDialog();
                if (!string.IsNullOrEmpty(fileBrowser.FileName))
                {
                    _userDbPath = fileBrowser.FileName;
                    if(_userDbPath == DbPath)
                    {
                        Growl.Info("Выбранная БД уже загружена.");
                        return;
                    }
                    await TryConnectAsync(_userDbPath);
                }

            });
            UpdateDataBaseMigration = new RelayCommand(async () =>
            {
                var path = _dbCheckService.CheckedPath;
                if (string.IsNullOrEmpty(path)) return;

                
                try
                {
                    
                    Growl.Info(new GrowlInfo
                    {
                        Message = $"Создание резервной копии БД...",
                        StaysOpen = true,
                        ShowCloseButton = true,
                        ShowDateTime = false,
                        WaitTime = 5
                    });
                    var (result,backupPath) = await _dbProvider.BackupAndMigrateAsync(path);
                    if (!result.Ok)
                    {
                        Growl.Error(result.Message);
                        return;
                    }
                    if (!await TryConnectAsync(path)) return;

                    if (!File.Exists(backupPath)) return;
                    var answer2 = HandyControl.Controls.MessageBox.Show(
                       "Удалить ранее созданую копию БД?",
                       "Обновление БД", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (answer2 != MessageBoxResult.Yes) return;
                    File.Delete(backupPath);
                }
                catch (Exception ex)
                {
                    Growl.Clear();
                    System.Windows.MessageBox.Show(ex.Message, "Ошибка при обновлении БД");
                    _data.IsDataBaseConnect = false;
                }
            });
            NavigateToPathDB = new RelayCommand(() =>
            {
                string? directoryPath = Path.GetDirectoryName(DbPath);
                if (Directory.Exists(directoryPath))
                {
                    Process.Start("explorer.exe", directoryPath);
                }
            });
            
            CreateNewDataBase = new RelayCommand(async () =>
            {
                if (string.IsNullOrEmpty(DbPath))
                {
                    var path = AppPaths.DefaultDbPath;
                    if (!File.Exists(path))
                    {
                        var opts = new DbContextOptionsBuilder()
                            .UseSqlite($"DataSource={path}")      // ReadWriteCreate
                            .AddInterceptors(new AuditInterceptor())
                            .Options;
                        using var db = new AppDBContext(opts);
                        await db.Database.MigrateAsync();
                        Growl.Info("Создана новая БД.");
                    }
                    DbPath =path;
                    AppPaths.SaveDbPath(path);
                }
            },()=> { return string.IsNullOrEmpty(DbPath); });
            CreateBackupDB = new RelayCommand(() =>
            {
                if (string.IsNullOrEmpty(AppPaths.BackupDbPath))
                    Growl.Ask("Необходимо выбрать папку для резервных копий БД.", isConfirmed =>
                    {
                        if (isConfirmed)
                        {
                            FolderBrowserDialog folderBrowser = new FolderBrowserDialog();
                            folderBrowser.Multiselect = false;
                            folderBrowser.ShowDialog();
                            if (!string.IsNullOrEmpty(folderBrowser.SelectedPath))
                            {
                                Settings.Default.BackupDBPath = folderBrowser.SelectedPath;
                                Settings.Default.Save();
                            }
                        }
                        return true;
                    });
                else
                    dbProvider.CreateBackupDB(AppPaths.BackupDbPath);
            });
            CheckDataBase = new RelayCommand(async () => { await _dbCheckService.RunAsync(DbPath); });
        }

        private async Task<bool> TryConnectAsync(string userDbPath)
        {
            try
            {
                var result = await _dbCheckService.RunAsync(userDbPath);

                if (!result.Ok)
                {
                    Growl.Error(_dbCheckService.CheckError);
                    return false;
                }

                string newDbPath = _userDbPath;
                _dbProvider.ChangeDataBase(newDbPath);
                AppPaths.SaveDbPath(newDbPath);
                DbPath = _userDbPath;
                DbName = Path.GetFileName(DbPath);
                Growl.Success("Выбрана новая База Данных");
                _data.IsDataBaseConnect = true;
                return true;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(ex.Message, "Ошибка при изменение БД", System.Windows.MessageBoxButton.OK);
                _data.IsDataBaseConnect = false;
                return false;
            }
        }

      
        
        public ICommand ChangeDataBase { get; private set; }
        public ICommand NavigateToPathDB { get; }
        public ICommand LoadMoreLogs { get; }
        public ICommand CopyLog { get; }
        public ICommand ShowFullLog { get; }
        public ICommand UpdateDataBaseMigration { get; }
        public ICommand CreateNewDataBase { get; }
        public ICommand CreateBackupDB { get; }
        public ICommand CheckDataBase { get; }  
    }
}
