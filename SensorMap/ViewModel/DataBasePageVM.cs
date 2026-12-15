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
        private ILogEntryService _logService;
        private string _logSearch = "";
        private bool _onlyErrors;
        private string _userDbPath = string.Empty;
        private DbActionLogs? _selectedLog;

        public IDbCheckService Check => _dbCheckService;
        public ObservableCollection<DbActionLogs> Logs => _logService.Logs; 
        
        public bool CanLoadMore => _logService.CanLoadMore;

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
        public ICollectionView LogsView { get; }

        public string LogSearch
        {
            get => _logSearch;
            set { this.RaiseAndSetIfChanged(ref _logSearch, value); LogsView.Refresh(); }
        }

        public bool OnlyErrors
        {
            get => _onlyErrors;
            set { this.RaiseAndSetIfChanged(ref _onlyErrors, value); LogsView.Refresh(); }
        }
        public DbActionLogs? SelectedLog
        {
            get => _selectedLog;
            set => this.RaiseAndSetIfChanged(ref _selectedLog, value);
        }
        public ViewModelActivator Activator { get; } = new ViewModelActivator();
        public DataBasePageVM(IDataBaseProvider dbProvider, IDataService data,IDbCheckService check, ILogEntryService logService)
        {
            _dbCheckService = check;
            _dbProvider = dbProvider;
            _data = data;
            _logService = logService;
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
            LoadMoreLogs = new RelayCommand(() =>
            {
                _logService.LoadMore();
                this.RaisePropertyChanged(nameof(CanLoadMore));
            });
            LogsView = CollectionViewSource.GetDefaultView(Logs);
            LogsView.Filter = o =>
                o is DbActionLogs l
                && (!OnlyErrors || l.Kind == DbActionKind.Error)
                && (string.IsNullOrWhiteSpace(LogSearch)
                    || l.Description.Contains(LogSearch, StringComparison.CurrentCultureIgnoreCase));

            CopyLog = new RelayCommand(() =>
            {
                if (SelectedLog == null) return;
                var text = $"{SelectedLog.Timestamp:dd.MM.yyyy HH:mm:ss} [{SelectedLog.KindText}] {SelectedLog.Description}";
                if (!string.IsNullOrEmpty(SelectedLog.Technical))
                    text += Environment.NewLine + SelectedLog.Technical;
                System.Windows.Clipboard.SetText(text);
            });
            ShowFullLog = new RelayCommand(() =>
            {
                if (SelectedLog == null) return;
                string text = SelectedLog.Description;
                if(SelectedLog.Kind==DbActionKind.Error && !string.IsNullOrEmpty(SelectedLog.Technical))
                    text += Environment.NewLine + SelectedLog.Technical;
                HandyControl.Controls.MessageBox.Show(text, "Текст лога", System.Windows.MessageBoxButton.OK);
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
            });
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
    }
}
