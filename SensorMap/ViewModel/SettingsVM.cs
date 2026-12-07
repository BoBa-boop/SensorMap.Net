using CommunityToolkit.Mvvm.Input;
using HandyControl.Controls;
using HandyControl.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using NLog;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.EF;
using SensorMap.Interfaces;
using SensorMap.Model;
using SensorMap.Properties;
using SensorMap.Services;
using SensorMap.Services.UpdateService;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace SensorMap.ViewModel
{
    public class SettingsVM:ReactiveObject
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly IAppDbContextFactory dbContextFactory;
        private readonly Updater _updater = new();
        private IAuthorization _auth;
        private IJsonSerialization _json;
        private SettingsApp? settings;
        private string _backupPath = AppPaths.BackupDbPath;
        [Reactive]public SettingsApp? MySettings { get => settings; set => settings = value; }
        [Reactive]
        public ObservableCollection<string> DataBaseTablesName { get => dataBaseTablesName; set => this.RaiseAndSetIfChanged(ref dataBaseTablesName, value); }
        [Reactive] public string DbBackupPath { get =>  _backupPath;  set => this.RaiseAndSetIfChanged(ref _backupPath, value); }
        #region Updater
        public string VersionText => _updater.CurrentVersion is { } v ? $"Версия {v}" : "Версия: режим отладки";
        private bool isBusy;
        public bool IsBusy
        {
            get { return isBusy; }
            set { isBusy = value; }
        }
        private int progress;
        public int Progress
        {
            get { return progress; }
            set { progress = value; }
        }
        private string updStatus = string.Empty;
        private ObservableCollection<string> dataBaseTablesName = new ObservableCollection<string>();

        [Reactive]public string UpdateStatus
        {
            get { return updStatus; }
            set => this.RaiseAndSetIfChanged(ref updStatus, value);
        }
        #endregion
        public SettingsVM(IAuthorization authorization, IJsonSerialization jsonSerialization,IAppDbContextFactory appDb)
        {
            _auth = authorization;
            dbContextFactory = appDb;
            _json = jsonSerialization;
            GetTablesName();
            if (Path.Exists(SettingsApp.SettingsPath)) MySettings = _json.ReadFromJsonFile<SettingsApp>(SettingsApp.SettingsPath);
            else 
            {
                MySettings = new SettingsApp();
                MySettings.MenuImages = new(new[] { "", "", "" });
                _json.WriteToJsonFile<SettingsApp>(SettingsApp.SettingsPath, MySettings);
            }

            CreateRecoveryCodes = new RelayCommand(() => _auth.GenerateRecoveryCodes());
            SaveMenuImages = new RelayCommand(() => _json.WriteToJsonFile(SettingsApp.SettingsPath, MySettings));
            CheckUpdateCommand = new RelayCommand(async () => await CheckForUpdates(askUser: true));
            CreateBackupDbPathCommand = new RelayCommand(() =>
            {
                FolderBrowserDialog folderBrowser = new FolderBrowserDialog();
                folderBrowser.Multiselect = false;
                folderBrowser.ShowDialog();
                if (!string.IsNullOrEmpty(folderBrowser.SelectedPath))
                {
                    Settings.Default.BackupDBPath = folderBrowser.SelectedPath;
                    DbBackupPath = folderBrowser.SelectedPath;
                    Settings.Default.Save();
                }
            });
        }

        private void GetTablesName()
        {
            using var db = dbContextFactory.CreateReadableContext(DbCheckHelper.ReadOnlyConnectionString(AppPaths.GetDbPath()));
            var expected = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entity in db.Model.GetEntityTypes())
            {
                var table = entity.GetTableName();
                if (table == null) continue; 

                var storeId = StoreObjectIdentifier.Table(table, entity.GetSchema());
                if (!expected.TryGetValue(table, out var cols))
                    expected[table] = cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var prop in entity.GetProperties())
                {
                    var col = prop.GetColumnName(storeId);
                    if (col != null) cols.Add(col);
                }
                DataBaseTablesName.Add(table);
            }
        }

        public ICommand CreateRecoveryCodes { get;private set; }
        public ICommand SaveMenuImages { get; }
        public ICommand CheckUpdateCommand { get; }
        public ICommand CreateBackupDbPathCommand { get; }

        public async Task CheckForUpdates(bool askUser)
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                UpdateStatus = "Проверка обновления";
                if (!_updater.IsInstalled)
                {
                    UpdateStatus = "Обновление работают только в установленной версии";
                    return;
                }
                if (!await _updater.CheckAsync())
                {
                    UpdateStatus = "Установлена последняя версия";
                    return;
                }
                var question = $"Доступна новая версия {_updater.NewVersion}. Установить сейчас?";
                if (askUser && HandyControl.Controls.MessageBox.Show(question, "Обновление", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question)
                    != System.Windows.MessageBoxResult.Yes)
                {
                    UpdateStatus = $"Доступна новая версия {_updater.NewVersion}";
                    return;
                }
                UpdateStatus = "Скачивание...";
                await _updater.DownloadAsync(p => App.Current.Dispatcher.Invoke(() => Progress = p));
                UpdateStatus = "Установка, приложение перезапуститься...";
                _updater.ApplyAndRestart();
            }
            catch (Exception ex)
            {
                UpdateStatus = "Не удалось проверить обновления";
                Logger.Error(ex,ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
