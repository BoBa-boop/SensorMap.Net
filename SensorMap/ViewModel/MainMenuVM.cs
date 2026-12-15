using CommunityToolkit.Mvvm.Input;
using HandyControl.Controls;
using HandyControl.Data;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.Interfaces;
using SensorMap.Model;
using SensorMap.Services.UpdateService;
using SensorMap.View;
using System;
using System.Collections.ObjectModel;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Reactive.Disposables;
using System.Windows.Input;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace SensorMap.ViewModel
{
    public class MainMenuVM:ReactiveObject, IActivatableViewModel
    {
#if DEBUG
        private readonly Updater _updater = new(simulate: true) { SimulateFailure = true };
#else
private readonly Updater _updater = new();
#endif
        private bool isChecked = false;
        private INavigation _nav;
        private IAuthorization _auth;
        private IJsonSerialization _json;
        private SettingsApp settings;
        [Reactive] public SettingsApp MySettings { get => settings; set => settings = value; }

        private ObservableCollection<string> _images;

        public ObservableCollection<string> MenuImages
        {
            get { return _images; }
            set => this.RaiseAndSetIfChanged(ref _images, value);
        }
        public ViewModelActivator Activator { get; } = new ViewModelActivator();
        public MainMenuVM(IAuthorization authorization, IJsonSerialization jsonSerialization,INavigation navigation)
        {
            _auth = authorization;
            _nav = navigation;
            _json = jsonSerialization;
            Task.Run(async () => {
                await CheckForUpdates(askUser: true);
            });
            
            this.WhenActivated((CompositeDisposable disposables) => {
                
                if (Path.Exists(SettingsApp.SettingsPath)) MySettings = _json.ReadFromJsonFile<SettingsApp>(SettingsApp.SettingsPath);
                else
                {
                    MySettings = new SettingsApp();
                    MySettings.MenuImages = new(new[] { "", "", "" });
                    _json.WriteToJsonFile<SettingsApp>(SettingsApp.SettingsPath, MySettings);
                }
                var listImages = MySettings.MenuImages.Where(x => !string.IsNullOrEmpty(x)).ToList();
                MenuImages = new(listImages);
            });
        }

        private async Task CheckForUpdates(bool askUser)
        {
            if (isChecked) return;
            isChecked = true;
            try
            {
                if (!_updater.IsInstalled || !await _updater.CheckAsync())
                {
                    return;
                }
                var question = $"Доступна новая версия {_updater.NewVersion}. Установить сейчас?";
                if (askUser && HandyControl.Controls.MessageBox.Show(question, "Обновление", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question)
                    != System.Windows.MessageBoxResult.Yes)
                {
                    return;
                }
                bool status = await _updater.DownloadAsync();
                if (status == false)
                {
                    return;
                }
                _updater.ApplyAndRestart();
            }
            catch
            {
            }
            finally
            {
                isChecked = false;
            }
        }

        private async void UpdateAsync()
        {
            bool status = await _updater.DownloadAsync();
            if (status == false) return;
            _updater.ApplyAndRestart();
            
        }
        
    }
}
