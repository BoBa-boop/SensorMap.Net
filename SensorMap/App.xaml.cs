using HandyControl.Controls;
using HandyControl.Data;
using HandyControl.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NLog;
using ReactiveUI;
using SensorMap.EF;
using SensorMap.Interfaces;
using SensorMap.Logging;
using SensorMap.Model;
using SensorMap.Properties;
using SensorMap.Services;
using SensorMap.Services.UpdateService;
using SensorMap.View;
using SensorMap.ViewModel;
using System.IO;
using System.Reflection;
using System.Runtime;
using System.Windows;
using System.Windows.Shapes;
using Velopack;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using Path = System.IO.Path;

namespace SensorMap
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected Mutex? Mutex;
        private ServiceProvider _serviceProvider = null!;
        private SettingsApp MySettings;
        private string CurrentVersion() => new Updater().CurrentVersion ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "debug";
        protected override void OnStartup(StartupEventArgs e)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsApp.SettingsPath)!);
#if DEBUG == true
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                MessageBox.Show($"Fatal error: {args.ExceptionObject}");
                Environment.Exit(1);
            };
            DispatcherUnhandledException += (s, args) =>
            {
                MessageBox.Show($"UI error: {args.Exception.Message}");
                args.Handled = true;
            };
#endif
            VelopackApp.Build().Run();
            IServiceCollection services = new ServiceCollection();
            ConfigurationServiceces(services);
            _serviceProvider = services.BuildServiceProvider();
            _serviceProvider.GetRequiredService<EditIdleService>();
            if (IsStartOneApp(e))
            {
                if (Settings.Default.UpgradeRequired)
                {
                    Settings.Default.Upgrade();
                    Settings.Default.UpgradeRequired = false;
                    Settings.Default.Save();
                }
                ConfigHelper.Instance.SetLang("ru");
                var menuApp = _serviceProvider.GetRequiredService<MainWindow>();
                var navigation = _serviceProvider.GetRequiredService<INavigation>();
                navigation.SetMainWindow(menuApp);
                menuApp.Show();
                AnalyzeDataBase();
            }
        }
        private SettingsApp LoadAppSettings()
        {
            var json = _serviceProvider.GetRequiredService<IJsonSerialization>();
            return Path.Exists(SettingsApp.SettingsPath)
                ? json.ReadFromJsonFile<SettingsApp>(SettingsApp.SettingsPath) ?? new SettingsApp()
                : new SettingsApp();
        }
        private void SaveCheckedVersion()
        {
            // перечитываем файл, чтобы не затереть изменения, сделанные в настройках
            var s = LoadAppSettings();
            s.AppVersion = CurrentVersion();
            _serviceProvider.GetRequiredService<IJsonSerialization>()
                .WriteToJsonFile(SettingsApp.SettingsPath, s);
        }
        private async void AnalyzeDataBase()
        {

            var factory = _serviceProvider.GetRequiredService<IAppDbContextFactory>();
            var data = _serviceProvider.GetRequiredService<IDataService>();
            var provider = _serviceProvider.GetRequiredService<IDataBaseProvider>();
            var currentPath = Settings.Default.CurrentDbPath;
            
            var navigation = _serviceProvider.GetRequiredService<INavigation>();
            var checkedService = _serviceProvider.GetRequiredService<IDbCheckService>();
           
            try
            {
                if (string.IsNullOrEmpty(AppPaths.GetDbPath()))
                {
                    var res = MessageBox.Show("Путь к Базе Данных пуст. Создать новую Базу Данных?", "Информация", MessageBoxButton.YesNo);
                    if (res != MessageBoxResult.Yes) return;
                    // первый запуск: создаём БД по умолчанию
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
                    factory.SetDbPath(path);
                    AppPaths.SaveDbPath(path);
                }
                var appSettings = LoadAppSettings();
                bool appUpdated = appSettings.AppVersion != CurrentVersion();
                bool skipCheck = !appSettings.IsNeedCheckDb && !appUpdated && File.Exists(factory.DbPath);

                if (skipCheck)
                {
                    data.IsDataBaseConnect = true;
                    return;
                }
                Growl.Ask(new GrowlInfo
                {
                    Message = $"Проверка БД...",
                    StaysOpen = true,
                    CancelStr=string.Empty,
                    IsCustom=true,
                    IconKey="InfoGeometry",
                    IconBrushKey="InfoBrush",
                    ShowCloseButton = true,
                    ShowDateTime = false,
                    ConfirmStr = "Показать этапы",
                    ActionBeforeClose = isConfirmed =>
                    {
                        if (isConfirmed)
                            navigation.NavigateTo<DataBasePageVM>();
                        return true;
                    }
                });
                var result = await checkedService.RunAsync(factory.DbPath);

                Growl.Clear();
                if (result.Ok)
                {
                    data.IsDataBaseConnect = true;
                    SaveCheckedVersion();
                    Growl.Success("Проверка БД завершена успешно.");
                }
                else if (result.Kind == FailureKind.NeedsMigration)
                {
                    data.IsDataBaseConnect = false;
                    Growl.Ask("Проверка БД:\rНеобходимо обновить миграции БД. Выполнить обновление?", isConfirmed =>
                    {
                        if (isConfirmed)
                        {
                            _ = MigrateAsync(provider, checkedService, currentPath, data);
                        }
                        return true;
                    });
                }
                else
                {
                    Growl.Error($"Проверка БД:\r{result.Message}.");
                    data.IsDataBaseConnect = false;
                }
            }
            catch(Exception ex)
            {
                data.IsDataBaseConnect = false;
                Growl.Clear();
                Growl.Error($"Ошибка проверки БД:\r{ex.Message}");
            }
        }

        
        private async Task MigrateAsync(IDataBaseProvider provider,IDbCheckService checkService, string path,IDataService data)
        {
            try
            {
                var (migrateResult, _) = await provider.BackupAndMigrateAsync(path);
                if (!migrateResult.Ok)
                {
                    Growl.Clear();
                    Growl.Error($"Обновление БД: \r{migrateResult.Message}");
                    data.IsDataBaseConnect = false;
                    return;
                }
                var result = await checkService.RunAsync(path);
                Growl.Clear();
                if (result.Ok)
                {
                    data.IsDataBaseConnect = true; 
                    SaveCheckedVersion();
                    Growl.Success("БД обновлена, проверка завершена успешно.");
                }
                else
                {
                    data.IsDataBaseConnect = false;
                    Growl.Error($"Проверка БД:\r{result.Message}.");
                }
            }
            catch(Exception ex)
            {
                data.IsDataBaseConnect= false;
                Growl.Clear();
                Growl.Error($"Ошибка обновления БД:\r{ex.Message}.");
            }
        }
        private static void ConfigurationServiceces(IServiceCollection services)
        {
            services.AddSingleton<MainWindow>(provider =>
            {
                var window = new MainWindow();
                window.DataContext = provider.GetRequiredService<MainWindowVM>();
                return window;
            });
            //Регистрация окон
            services.AddTransient<AuthorizationWindow>();
            services.AddTransient<DeviceInfo>();
            services.AddTransient<SensorAddInfo>();
            //Регистрация VM
            services.AddSingleton<MainWindowVM>();
            services.AddSingleton<MainMenuVM>();
            services.AddTransient<MechanismVM>();
            services.AddTransient<SensorVM>();
            services.AddTransient<DataBasePageVM>();
            services.AddTransient<LogsViewModel>();
            services.AddTransient<SectorsVM>();
            services.AddTransient<CRUD_VM>();
            services.AddTransient<Devices_VM>();
            services.AddTransient<SettingsVM>();
            services.AddTransient<AuthVM>();

            //Регистрация сервисы
            services.AddSingleton<IAppDbContextFactory>(new DBContextFactory(AppPaths.GetDbPath()));
            services.AddSingleton<IDataService, DataService>();
            services.AddSingleton<IDataBaseProvider, DataBaseProvider>();
            services.AddSingleton<IDbCheckService, DbCheckService>();
            services.AddSingleton<INavigation, NavigationService>();
            services.AddSingleton<ITempImage,TempImage>();
            services.AddTransient<IJsonSerialization, JsonSerializationService>();
            services.AddScoped<IPasswordHash,PasswordHashService>();
            services.AddTransient<IAuthorization, AuthorizationService>();
            services.AddSingleton<IFileManagment, FileManagmentService>();
            services.AddTransient<IClipboard, ClipboardService>();
            services.AddSingleton<EditIdleService>();
            services.AddSingleton<PlcConnectionService>();
            // Регистрация для создания VM без параметров
            services.AddSingleton<Func<Type, ReactiveObject>>(serviceProvider => viewModelType =>
            (ReactiveObject)serviceProvider.GetRequiredService(viewModelType));

            // Регистрация для создания VM с параметрами
            services.AddSingleton<Func<Type, object, ReactiveObject>>(provider => (type, parameter) =>
            {
                var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

                foreach (var constructor in constructors)
                {
                    var parameters = constructor.GetParameters();

                    // Создаем массив параметров для Invoke
                    var resolvedArguments = new List<object>();

                    foreach (var paramInfo in parameters)
                    {
                        if (paramInfo.ParameterType.IsAssignableFrom(parameter.GetType()))
                            resolvedArguments.Add(parameter); // Добавляем внешний параметр
                        else
                            resolvedArguments.Add(provider.GetRequiredService(paramInfo.ParameterType)); // Разрешаем интерфейс или другой тип через DI
                    }

                    return (ReactiveObject)constructor.Invoke(resolvedArguments.ToArray());
                }
                throw new InvalidOperationException("Конструктор не найден");
            });
            services.AddSingleton<ILogEntryService, LogEntryService>();

            NLog.LogManager.Setup().LoadConfiguration(builder => {
                builder.ForLogger().FilterMinLevel(LogLevel.Info).FilterMaxLevel(LogLevel.Fatal)
                    .WriteToFile(fileName: Path.Combine(AppPaths.DataDir,"LogDb.txt"), archiveAboveSize: 1048576, maxArchiveFiles: 5);
            });
        }

        

        private bool IsStartOneApp(StartupEventArgs e)
        {
            Mutex = new Mutex(true, ResourceAssembly.GetName().Name);
            if (!Mutex.WaitOne())
            {
                Current.Shutdown();
                MessageBox.Show("Приложение уже запущено!", "Ошибка запуска", MessageBoxButton.OK);
                return false;
            }
            else
            {
                return true;
            }
        }
        
    }

}
