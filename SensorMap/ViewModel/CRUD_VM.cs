using CommunityToolkit.Mvvm.Input;
using DynamicData;
using DynamicData.Binding;
using HandyControl.Controls;
using HandyControl.Data;
using HandyControl.Expression.Shapes;
using HandyControl.Properties.Langs;
using HandyControl.Tools;
using Microsoft.EntityFrameworkCore;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.Behaviors;
using SensorMap.Commands.AdditionalCommands;
using SensorMap.Converters;
using SensorMap.EF;
using SensorMap.Interfaces;
using SensorMap.Logging;
using SensorMap.Model;
using SensorMap.Services;
using SensorMap.Services.Logger;
using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory.Database;
using Application = System.Windows.Application;
using MessageBox = HandyControl.Controls.MessageBox;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;

namespace SensorMap.ViewModel
{
    public class CRUD_VM : ReactiveObject, IActivatableViewModel
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private readonly IJsonSerialization _json;
        private readonly IDataService _service; 
        private readonly ITempImage _tempImage;
        private IAppDbContextFactory _appDbContextFactory;
        private bool isEditMode;
        private bool _loadInProgress;
        private int _pendingTabIndex = -1;
        private bool _firstPageLoaded;
        private bool _secondPageLoaded;
        private bool _thirdPageLoaded;
        private bool _devicesLoaded;
        private int selectedTabIndex;
        private bool isExpanded = true;
        private ObservableCollection<SensorType> sensorTypes;
        private ObservableCollection<DeviceType> deviceTypes;
        private ObservableCollection<Sector> sectors;
        private ObservableCollection<Mechanism> mechanisms;
        private ObservableCollection<Sensor> sensors;
        private ObservableCollection<Device> devices;
        
        private readonly Dictionary<int, UndoRedoStack> _undoRedoStacks = new();
        private IDisposable? _undoSub;
        private IDisposable? _redoSub;
        private bool _isLoaded;
        private bool _fourthPageLoaded;
        private DeviceType _selDevType;
        private readonly Dictionary<DeviceType, IDisposable> _plcWatchers = new();
        private INotifyCollectionChanged? _watchedDeviceTypes;
        private ObservableCollection<Device> _plcDev;

        private UndoRedoStack CurrentStack
        {
            get
            {
                if (!_undoRedoStacks.ContainsKey(SelectedTabIndex))
                    _undoRedoStacks[SelectedTabIndex] = new UndoRedoStack();
                return _undoRedoStacks[SelectedTabIndex];
            }
        }
        [Reactive] public bool IsEditMode { get => isEditMode; set { this.RaiseAndSetIfChanged(ref isEditMode, value); } }
        public bool CanUndo => CurrentStack?.CanUndo ?? false;
        public bool CanRedo=> CurrentStack?.CanRedo ?? false;
        [Reactive] public INavigation Navigation { get; set; }
        #region Sources
        [Reactive] public ObservableCollection<Sector> Sectors { get => sectors; set => this.RaiseAndSetIfChanged(ref sectors, value); }
        [Reactive] public ObservableCollection<Mechanism> Mechanisms { get => mechanisms; set => this.RaiseAndSetIfChanged(ref mechanisms, value); }
        [Reactive] public ObservableCollection<Sensor> Sensors { get => sensors; set => this.RaiseAndSetIfChanged(ref sensors, value); }
        [Reactive] public ObservableCollection<Device> Devices { get => devices; set => this.RaiseAndSetIfChanged(ref devices, value); }
        [Reactive] public ObservableCollection<Device> PLC_Devices { get => _plcDev; set => this.RaiseAndSetIfChanged(ref _plcDev, value); }
        [Reactive] public ObservableCollection<SensorType> SensorTypes 
        { 
            get => sensorTypes; 
            set => this.RaiseAndSetIfChanged(ref sensorTypes,value); 
        }
        [Reactive] public ObservableCollection<DeviceType> DeviceTypes { get => deviceTypes; set => this.RaiseAndSetIfChanged(ref deviceTypes,value); }
        #endregion
        [Reactive] public int SelectedTabIndex { get => selectedTabIndex; set => this.RaiseAndSetIfChanged(ref selectedTabIndex, value); }
        [Reactive] public bool IsExpanded { get => isExpanded; set => this.RaiseAndSetIfChanged(ref isExpanded, value); }
        public bool IsLoading { get => _isLoaded; set => this.RaiseAndSetIfChanged(ref _isLoaded, value); }
        public DeviceType SelectedDeviceType { get => _selDevType; set { this.RaiseAndSetIfChanged(ref _selDevType, value); } }

        public ViewModelActivator Activator { get; } = new ViewModelActivator();

        public CRUD_VM(IDataService service, IAppDbContextFactory cxFactory,
            IJsonSerialization json, INavigation nav, ITempImage tempImage)
        {
            Navigation = nav;
            _tempImage = tempImage;
            _json = json;
            _appDbContextFactory = cxFactory;
            _service = service;
            #region Commands
            ShowCommand = new RelayCommand<object>((obj) =>
            {
                if (obj is Sensor)
                    Navigation.NavigateTo<SensorVM>(obj);
                if (obj is Device)
                    Navigation.NavigateTo<Devices_VM>(obj);
            });
            
            SaveCommand = new RelayCommand<object>((arg) =>
            {
                if (arg is null) return;
                var name = arg.GetType()?.GetProperty("Name")?.GetValue(arg);
                using (var dBContext = _appDbContextFactory.CreateDbContext())
                {
                    try
                    {
                        if (arg is DeviceType deviceType && deviceType.IsPLC)
                        {
                            var otherPlcType = dBContext.DeviceTypes
                                .AsNoTracking()
                                .FirstOrDefault(t => t.IsPLC && t.Id != deviceType.Id);
                            if (otherPlcType != null)
                            {
                                deviceType.IsPLC = false;
                                Growl.Warning($"Тип ПЛК уже задан:'{otherPlcType.Name}'. Сначала снимите галочку у него и сохраните.");
                            }
                        }

                        var original = _service.GetOriginalEntry(dBContext, arg);
                        if (original != null && dBContext.ChangeTracker.HasChanges())
                            dBContext.Entry(original).CurrentValues.SetValues(arg);
                        else
                        {
                            if (original != null)
                                dBContext.Entry(original).State = EntityState.Detached;
                            dBContext.Update(arg);
                        }
                        foreach (var fileEntry in dBContext.ChangeTracker.Entries<HelpfulFile>())
                        {
                            if (fileEntry.State != EntityState.Added)
                                fileEntry.Property(f => f.ImageFile).IsModified = false;
                        }
                        dBContext.SaveChanges();
                        arg.GetType()?.GetProperty("IsModified")?.SetValue(arg, false);
                        Growl.Success(new GrowlInfo
                        {
                            Message = "Данные в БД изменены",
                            CancelStr = "Ignore",
                            ShowDateTime = false,
                            WaitTime = 2
                        });
                    }
                    catch
                    {
                        Growl.Error("Ошибка при изменение БД");
                        Logger.Error("Ошибка при изменение {0} в БД,", name);
                    }
                }

            });
            DeleteCommand = new RelayCommand<object>(async (arg) =>
            {
                if (arg is null) return;

                object[] values = (object[])arg;
                var type = ChangeDescriber.TypeName(values[0].GetType());
                var collection = values[1];
                var name = ChangeDescriber.NameOf(values[0]);
                using (var dBContext = _appDbContextFactory.CreateDbContext())
                {
                    var blocked = await DeletionGuard.CheckAsync(dBContext, values[0]);
                    if (blocked != null)
                    {
                        DbLog.Write(new DbActionLogs
                        {
                            Timestamp = DateTime.Now,
                            Kind = DbActionKind.Error,
                            EntityType = type,
                            Description = blocked
                        });
                        return;
                    }
                    try
                    {

                        var result = System.Windows.MessageBox.Show("Вы действительно хотите удалить строчку?", "Подтверждение",
                                MessageBoxButton.YesNo, MessageBoxImage.Question);
                        if (result == MessageBoxResult.Yes)
                        {
                            if (dBContext.Entry(values[0]).IsKeySet)
                            {
                                dBContext.Entry(values[0]).State = EntityState.Deleted;
                                dBContext.SaveChanges();
                                Growl.Success(new GrowlInfo
                                {
                                    Message = "Данные удалены!",
                                    CancelStr = "Ignore",
                                    ShowDateTime = false,
                                    WaitTime = 2
                                });
                            }
                            if (values[1] is ICollectionView collectionView)
                            {
                                collection = collectionView.SourceCollection;
                                if (collection is IList list)
                                    list?.Remove(values[0]);
                                collectionView.Refresh();
                            }
                            else if (collection is IList list)
                                list?.Remove(values[0]);
                            _firstPageLoaded = false;

                        }

                    }
                    catch (Exception ex)
                    {
                        DeletionGuard.RevertPendingChanges(dBContext);
                        var reason = SaveErrorExplainer.Explain(ex);
                        Growl.Error(new GrowlInfo
                        {
                            Message = "Ошибка при удаление!",
                            CancelStr = "Ignore",
                            ShowDateTime = false,
                            WaitTime = 2
                        });
                        Logger.Error(ex, $"Не удалось удалить {type} \"{name}\". Причина: {reason}");
                    }
                }

            });

            AddImage = new RelayCommand<object>((arg) =>
            {
                if (arg is null) return;
                var entityType = arg.GetType();
                OpenFileDialog openFileDialog = new OpenFileDialog();
                openFileDialog.Filter = "Файлы рисунков (*.bmp, *.jpg, *.png, *.jpeg)|*.bmp;*.jpg;*.png;*.jpeg|Все файлы (*.*)|*.*";

                if (openFileDialog.ShowDialog() == true)
                {
                    // Прочитаем выбранный файл в массив байтов
                    using (FileStream fs = new FileStream(openFileDialog.FileName, FileMode.Open, FileAccess.Read))
                    {
                        byte[] photoBytes = new byte[fs.Length];
                        fs.ReadExactly(photoBytes);
                        entityType.GetProperty("Image")?.SetValue(arg, photoBytes);
                        entityType.GetProperty("IsModified")?.SetValue(arg, true);
                    }
                }
            });
            ShowPreviewImage = new RelayCommand<object>((image) =>
            {
                if (image is byte[] img && img != null)
                {
                    var browser = new CustomImageBrowser(_tempImage.CreateImageFromBytes(img)) { Title = "Просмотр схемы" };
                    browser.ShowDialog();
                }
            });
            AddSensorType = new RelayCommand<string>((param) =>
            {
                if (param is null) return;

                var name = param;
                SensorType sType = new SensorType();
                sType.Name = name;
                sType.IsNew = true;
                IUndoRedoCommand command = new AddType<SensorType>(sType, SensorTypes);
                CurrentStack.Do(command);
            }, (param) =>
            {
                if (param == null) return false;
                if (SensorTypes != null && SensorTypes.Where(x => x.Name == param).Any()) return false;
                return !string.IsNullOrWhiteSpace(param);
            });
            AddDeviceType = new RelayCommand<string>((param) =>
            {
                if (param is null) return;

                var name = param;
                DeviceType dType = new DeviceType();
                dType.Name = name;
                dType.IsNew = true;
                IUndoRedoCommand command = new AddType<DeviceType>(dType, DeviceTypes);
                CurrentStack.Do(command);
            }, (param) =>
            {
                if (param == null) return false;
                if (DeviceTypes != null && DeviceTypes.Where(x => x.Name == param).Any()) return false;
                return !string.IsNullOrWhiteSpace(param.ToString());
            });
            RenameSensorType = new RelayCommand<object[]>((_params) =>
            {
                if (_params is null) return;
                if (_params[0] is null || _params[1] is null) return;
                if (_params[0] is SensorType sensorType)
                {
                    string newName = (string)_params[1];
                    string oldName = sensorType.Name;

                    IUndoRedoCommand command = new ChangeNameType<SensorType>(sensorType, oldName, newName, sensorType.IsNew);
                    CurrentStack.Do(command);
                }
            }, (param) =>
            {
                if (param == null) return false;
                if (string.IsNullOrEmpty((string)param[1])) return false;
                if (SensorTypes != null && SensorTypes.Where(x => x.Name == (string)param[1]).Any()) return false;
                if (param[0] is SensorType sType)
                {
                    return sType.Name != (string)param[1];
                }
                return param[0] is not null;
            });
            RenameDeviceType = new RelayCommand<object[]>((_params) =>
            {
                if (_params is null) return;
                if (_params[0] is null || _params[1] is null) return;
                if (_params[0] is DeviceType dType)
                {
                    string newName = (string)_params[1];
                    string oldName = dType.Name;

                    IUndoRedoCommand command = new ChangeNameType<DeviceType>(dType, oldName, newName, dType.IsNew);
                    CurrentStack.Do(command);
                }
            }, (param) =>
            {
                if (param == null) return false;
                if (string.IsNullOrEmpty((string)param[1])) return false;
                if (DeviceTypes != null && DeviceTypes.Where(x => x.Name == (string)param[1]).Any()) return false;
                if (param[0] is DeviceType sType)
                {
                    return sType.Name != (string)param[1];
                }
                return param[0] is not null;
            });
            DeleteDeviceType = new RelayCommand<DeviceType>(async (type) =>
            {
                try
                {
                    if (type is DeviceType deviceType && deviceType != null)
                    {
                        if (deviceType.Id != 0)
                        {
                            var res = System.Windows.MessageBox.Show($"Операция включает УДАЛЕНИЕ характеристик {deviceType.Name}! Подтвердите действие.",
                                "Подтверждение действий", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                            if (res == MessageBoxResult.OK)
                            {

                                using (var dBContext = _appDbContextFactory.CreateDbContext())
                                {
                                    var typeName = ChangeDescriber.TypeName(deviceType.GetType());
                                    var name = ChangeDescriber.NameOf(deviceType);
                                    string? blocked = await DeletionGuard.CheckAsync(dBContext, deviceType);
                                    if (blocked != null)
                                    {
                                        DbLog.Write(new DbActionLogs
                                        {
                                            Timestamp = DateTime.Now,
                                            Kind = DbActionKind.Error,
                                            EntityType = typeName,
                                            Description = blocked
                                        });
                                        return;
                                    }
                                    if (dBContext.DeviceTypes.Contains(deviceType))
                                    {
                                        dBContext.DeviceTypes.Remove(deviceType);
                                        dBContext.SaveChanges();
                                        DeviceTypes.Remove(deviceType);
                                    }
                                }
                            }
                        }
                        else
                        {
                            DeviceTypes.Remove(deviceType);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Growl.Error("Ошибка при удаления типа!");
                    Logger.Error(ex.Message, ex.InnerException);
                }
            },(type)=> { return type != null; });
            DeleteSensorType = new RelayCommand<SensorType>(async (type) => 
            {
                if (type is SensorType sensorType && sensorType != null)
                {
                    try
                    {
                        if (sensorType.Id != 0)
                        {
                            var res = System.Windows.MessageBox.Show($"Операция включает УДАЛЕНИЕ характеристик {sensorType.Name}! Подтвердите действие.",
                                "Подтверждение действий", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                            if (res == MessageBoxResult.OK)
                            {

                                using (var dBContext = _appDbContextFactory.CreateDbContext())
                                {
                                    var typeName = ChangeDescriber.TypeName(sensorType.GetType());
                                    var name = ChangeDescriber.NameOf(sensorType);
                                    string? blocked = await DeletionGuard.CheckAsync(dBContext, sensorType);
                                    if (blocked != null)
                                    {
                                        DbLog.Write(new DbActionLogs
                                        {
                                            Timestamp = DateTime.Now,
                                            Kind = DbActionKind.Error,
                                            EntityType = typeName,
                                            Description = blocked
                                        });
                                        return;
                                    }
                                    if (dBContext.SensorTypes.Contains(sensorType))
                                    {
                                        dBContext.SensorTypes.Remove(sensorType);
                                        dBContext.SaveChanges();
                                        SensorTypes.Remove(sensorType);
                                    }
                                }
                            }
                        }
                        else
                        {
                            SensorTypes.Remove(sensorType);
                        }
                    }
                    catch (Exception ex)
                    {
                        Growl.Error("Ошибка при удаления типа!");
                        Logger.Error(ex.Message, ex.InnerException);
                    }
                }
            }, (type) => { return type != null; });

            AddSensorCharacteristic = new RelayCommand<SensorType>((type) =>
            {
                if (type == null) return;
                if (type.Characteristics == null) return;
                var characteristic = new SensorCharacteristic() { Title = "Новая характеристика", SensorTypeId = type.Id };
                IUndoRedoCommand command = new AddCharacteristic<SensorType,SensorCharacteristic>(characteristic, type.Characteristics,type,type.IsNew);
                CurrentStack.Do(command);
                
            }, (type) => { return type != null && type.Characteristics != null; });
            AddDeviceCharacteristic = new RelayCommand<DeviceType>((type) =>
            {
                if (type == null) return;
                if (type.Characteristics == null) return;
                var characteristic = new DeviceCharacteristic() { Title = "Новая характеристика", DeviceTypeId = type.Id };
                IUndoRedoCommand command = new AddCharacteristic<DeviceType,DeviceCharacteristic>(characteristic, type.Characteristics, type, type.IsNew);
                CurrentStack.Do(command);
                
            }, (type) => { return type != null && type.Characteristics!=null; });
            DeleteSensorCharacteristic = new RelayCommand<object[]>((_params) =>
            {
                if (_params == null) return;
                if (_params[0] is SensorType sensorType && sensorType != null)
                {
                    SensorCharacteristic characteristic = _params[1] as SensorCharacteristic ?? new SensorCharacteristic();
                    if (characteristic.Id != 0)
                    {
                        var res = System.Windows.MessageBox.Show("Операция включает в себя удаление записанных данных в выбранный параметр.\r" +
                        $"Датчики имеющий тип {sensorType.Name} также утратят параметр и данные! Подтвердите действие.",
                        "Подтверждение действий", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                        if (res == MessageBoxResult.OK)
                        {
                            using (var dBContext = _appDbContextFactory.CreateDbContext())
                            {
                                dBContext.SensorCharacteristic.Remove(characteristic);
                                dBContext.SaveChanges();
                            }
                            DeleteFromFile(characteristic);
                        }
                    }
                    else
                    {
                        IUndoRedoCommand command = new DeleteCharacteristic<SensorType, SensorCharacteristic>(characteristic, sensorType.Characteristics, sensorType, sensorType.IsNew);
                        CurrentStack.Do(command);
                    }
                }

            }, (type) => { return type is null || type[0] != null; });
            DeleteDeviceCharacteristic = new RelayCommand<object[]>((_params) =>
            {
                if (_params == null) return;
                if (_params[0] is DeviceType deviceType && deviceType != null)
                {
                    DeviceCharacteristic characteristic = _params[1] as DeviceCharacteristic ?? new DeviceCharacteristic();

                    if (characteristic.Id != 0)
                    {
                        var res = System.Windows.MessageBox.Show("Операция включает в себя удаление записанных данных в выбранный параметр.\r" +
                    $"Устройства имеющий тип {deviceType.Name} также утратят параметр и данные! Подтвердите действие.",
                    "Подтверждение действий", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                        if (res == MessageBoxResult.OK)
                        {
                            using (var dBContext = _appDbContextFactory.CreateDbContext())
                            {
                                dBContext.DeviceCharacteristic.Remove(characteristic);
                                dBContext.SaveChanges();
                                DeleteFromFile(characteristic);
                            }
                        }
                    }
                    else
                    {
                        IUndoRedoCommand command = new DeleteCharacteristic<DeviceType, DeviceCharacteristic>(characteristic, deviceType.Characteristics, deviceType, deviceType.IsNew);
                        CurrentStack.Do(command);
                    }
                }

            }, (type) => { return type is null || type[0] != null; });
            
            
            ShowColorPicker = new RelayCommand<object>((s) =>
            {
                if (s is SensorType sensorType)
                {
                    var picker = new HandyControl.Controls.ColorPicker();
                    var window = new PopupWindow
                    {
                        PopupElement = picker,
                        ShowBorder = false,
                        ShowTitle = false,
                        AllowsTransparency = true,
                        WindowStyle = WindowStyle.None

                    };
                    picker.SelectedColorChanged += delegate { sensorType.Color = picker.SelectedBrush.ToString(); sensorType.IsNew = true; };
                    picker.Confirmed += delegate { sensorType.Color = picker.SelectedBrush.ToString(); window.Close(); };
                    picker.Canceled += delegate { window.Close(); };
                    window.Show();
                }
            }, (s) => { return s != null; });
            
            UndoCommand = new RelayCommand(()=>CurrentStack?.Undo());
            RedoCommand = new RelayCommand(()=>CurrentStack?.Redo());
            RecordEditCommand = new RelayCommand<IUndoRedoCommand>(command =>
            {
                if (command != null)
                {
                    CurrentStack.Do(command);
                }
            });
            
            #endregion


            
            this.WhenActivated(disposables =>
            {
                _service.WhenAnyValue(x => x.IsEditMode)
                    .BindTo(this, x => x.IsEditMode)
                    .DisposeWith(disposables);

                

                this.WhenAnyValue(x => x.SelectedTabIndex)
                    .Subscribe(RequestLoad)
                    .DisposeWith(disposables);

                this.WhenAnyValue(x => x.DeviceTypes)
                    .Subscribe(RewatchDeviceTypes);

                Disposable.Create(ClearPlcWatchers);
            });
        }

        

        private void SubscribeToCurrentStack()
        {
            _undoSub?.Dispose();
            _redoSub?.Dispose();
            var stack = CurrentStack;
            if (stack == null) return;
            _undoSub = stack.WhenAnyValue(x => x.CanUndo)
                .Subscribe(_ =>
                {
                    this.RaisePropertyChanged(nameof(CanUndo));
                });
            _redoSub = stack.WhenAnyValue(x => x.CanRedo)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(CanRedo)));
            this.RaisePropertyChanged(nameof(CanUndo));
            this.RaisePropertyChanged(nameof(CanRedo));
        }
        private void RewatchDeviceTypes(ObservableCollection<DeviceType>? collection)
        {
            ClearPlcWatchers();
            if(collection == null) return;
            foreach (var deviceType in collection)
            {
                WatchPlcFlag(deviceType);
            }
            collection.CollectionChanged += OnDeviceTypeChanged;
            _watchedDeviceTypes = collection;
        }

        private void OnDeviceTypeChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if(e.Action == NotifyCollectionChangedAction.Reset)
            {
                RewatchDeviceTypes(DeviceTypes);
                return;
            }
            if(e.OldItems != null)
            {
                foreach (DeviceType type in e.OldItems)
                {
                    UnWatchPlcFlag(type);
                }
            }
            if(e.NewItems != null)
            {
                foreach (DeviceType type in e.NewItems)
                {
                    WatchPlcFlag(type);
                }
            }
        }

        private void WatchPlcFlag(DeviceType deviceType)
        {
            if (_plcWatchers.ContainsKey(deviceType)) return;

            _plcWatchers[deviceType] = deviceType
                .WhenAnyValue(t => t.IsPLC)
                .Skip(1)
                .Where(isPlc => isPlc)
                .Subscribe(_ => OnPlcFlagChecked(deviceType));
        }

        private void OnPlcFlagChecked(DeviceType deviceType)
        {
            
            var existing = DeviceTypes.FirstOrDefault(t => t != deviceType && t.IsPLC);
            if (existing == null){ deviceType.IsNew = true; return; };

            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                deviceType.IsPLC = false;
                Growl.Warning($"Тип ПЛК уже задан: '{existing.Name}'. Сначала снимите галочку с этого типа и сохраните.");
            }));
        }
        private void UnWatchPlcFlag(DeviceType deviceType)
        {
            if (_plcWatchers.Remove(deviceType, out var watcher))
                watcher.Dispose();
        }

        private void ClearPlcWatchers()
        {
            if(_watchedDeviceTypes != null)
            {
                _watchedDeviceTypes.CollectionChanged -= OnDeviceTypeChanged;
                _watchedDeviceTypes = null;
            }
            foreach (var watcher in _plcWatchers.Values)
            {
                watcher.Dispose();
            }
            _plcWatchers.Clear();
        }
        #region LoadData
        private void RequestLoad(int index)
        {
            _pendingTabIndex = index;
            IsLoading = true;
            if (_loadInProgress) return;
            _ = RunLoadLoopAsync();
        }

        private async Task RunLoadLoopAsync()
        {
            _loadInProgress = true;
            try
            {
                await Dispatcher.Yield(DispatcherPriority.Background);
                while (_pendingTabIndex >= 0)
                {
                    
                    var index = _pendingTabIndex;
                    _pendingTabIndex = -1;
                    await LoadTabAsync(index);
                    await Dispatcher.Yield(DispatcherPriority.ContextIdle);
                }
            }
            finally
            {
                IsLoading = false;
                _loadInProgress = false;
            }
        }
        private async Task LoadPLCDevices()
        {
            var plc = await Task.Run(async () => 
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.Devices
                             .AsNoTracking()
                             .Where(d => d.DeviceType != null && d.DeviceType.IsPLC)
                             .OrderBy(d => d.Name)
                             .ToListAsync();
            });
            PLC_Devices = new(plc);
        }
        private async Task LoadTabAsync(int index)
        {
            try
            {
                switch (index)
                {
                    case 0:
                        await LoadFirstPageAsync();
                        SubscribeToCurrentStack();
                        IsExpanded = true;
                        break;
                    case 1:
                        await LoadPLCDevices();
                        await LoadSecondAsync();
                        SubscribeToCurrentStack();
                        IsExpanded = true;  
                        break;
                    case 2:
                        await LoadThirdAsync();
                        SubscribeToCurrentStack();
                        IsExpanded = true;
                        break;
                    case 3:
                        await LoadDevices();
                        SubscribeToCurrentStack();
                        IsExpanded = true;
                        break;
                    case 4:

                        await LoadAddictionalData();
                        SubscribeToCurrentStack();
                        IsExpanded = true;
                        break;
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, $"Ошибка загрузки данных вкладки {0}", index);
                Growl.Error("Ошибка при загрузке данных из БД");
            }
        }

        private async Task LoadAddictionalData()
        {
            if (_fourthPageLoaded) return;
            var sensorTypes = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.SensorTypes.AsNoTracking()
                   .Include(x => x.Characteristics).ToListAsync();
            });
            var deviceTypes = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.DeviceTypes.AsNoTracking()
                .Include(x => x.Characteristics).ToListAsync();
            });
            DeviceTypes = new(deviceTypes);

            SensorTypes = new(sensorTypes);

            _fourthPageLoaded = true;
        }

        private async Task LoadFirstPageAsync()
        {
            if (_firstPageLoaded) return;
            var sectors = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.Sectors.AsNoTracking()
                   .Include(x => x.Mechanisms).ToListAsync();
            });
            Sectors = new ObservableCollection<Sector>(sectors);
            _firstPageLoaded = true;
        }
        private async Task LoadSecondAsync()
        {
            if (_secondPageLoaded) return;

            var mechanisms = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.Mechanisms.AsNoTracking()
                    .Include(x => x.Files)
                    .Include(x => x.Sector)
                    .Include(x => x.Device)
                    .ThenInclude(d => d.DeviceType)
                    .AsSplitQuery()
                    .ToListAsync();
            });
            var collection = new ObservableCollection<Mechanism>(mechanisms);
            var view = CollectionViewSource.GetDefaultView(collection);
            ConfigureMechanismsView(view);
            Mechanisms = collection;
            _secondPageLoaded = true;
            
        }
        private async Task LoadThirdAsync()
        {
            if (_thirdPageLoaded) return;
            var sensors = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.Sensors.AsNoTracking()
                   .Include(x => x.SensorType).ToListAsync();
                 
            });
            var sensorTypes = await Task.Run(async () => 
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.SensorTypes.AsNoTracking()
                    .Include(x => x.Characteristics).ToListAsync();
            });
                var collection = new ObservableCollection<Sensor>(sensors);
                var view = CollectionViewSource.GetDefaultView(collection);
                ConfigureSensorsView(view);
                Sensors = collection;
                SensorTypes = new ObservableCollection<SensorType>(sensorTypes);
            _thirdPageLoaded = true;
        }
        private async Task LoadDevices()
        {
            if (_devicesLoaded) return;
            var devices = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.Devices
                   .Include(x => x.DeviceType).ToListAsync();

            });
            var deviceTypes = await Task.Run(async () =>
            {
                using var dbContext = _appDbContextFactory.CreateDbContext();
                return await dbContext.DeviceTypes.AsNoTracking()
                    .Include(x => x.Characteristics).ToListAsync();
            });
            var collection = new ObservableCollection<Device>(devices);
                var view = CollectionViewSource.GetDefaultView(collection);
                ConfigureDevicesView(view);
                Devices = collection;
                DeviceTypes = new ObservableCollection<DeviceType>(deviceTypes);
            _devicesLoaded = true;
        }
        #endregion
        #region GroupView
        private void ConfigureMechanismsView(ICollectionView view)
        {
            if(view is ICollectionViewLiveShaping liveColl)
            {
                liveColl.IsLiveSorting = true;
                liveColl.IsLiveGrouping = true;
                liveColl.LiveSortingProperties.Clear();
                liveColl.LiveGroupingProperties.Clear();
                //отслеживаемые свойства
                liveColl.LiveSortingProperties.Add(nameof(Mechanism.Sector));
                //
                liveColl.LiveGroupingProperties.Add(nameof(Mechanism.Sector));
                
            }
            using (view.DeferRefresh())
            {
                view.SortDescriptions.Add(new SortDescription("Sector.Name", ListSortDirection.Ascending));
                view.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
                view.GroupDescriptions.Add(new PropertyGroupDescription("Sector.Name"));
            }
        }

        private void ConfigureDevicesView(ICollectionView view)
        {
            if (view is ICollectionViewLiveShaping liveColl)
            {
                liveColl.IsLiveSorting = true;
                liveColl.IsLiveGrouping = true;
                liveColl.LiveSortingProperties.Clear();
                liveColl.LiveGroupingProperties.Clear();
                //отслеживаемые свойства
                liveColl.LiveSortingProperties.Add(nameof(Device.DeviceType));
                //
                liveColl.LiveGroupingProperties.Add(nameof(Device.DeviceType));

            }
            using (view.DeferRefresh())
            {
                view.SortDescriptions.Add(new SortDescription("DeviceType.Name", ListSortDirection.Ascending));
                view.GroupDescriptions.Add(new PropertyGroupDescription("DeviceType.Name"));
            }
        }

        private void ConfigureSensorsView(ICollectionView view)
        {
            if (view is ICollectionViewLiveShaping liveColl)
            {
                liveColl.IsLiveSorting = true;
                liveColl.IsLiveGrouping = true;
                liveColl.LiveSortingProperties.Clear();
                liveColl.LiveGroupingProperties.Clear();
                //отслеживаемые свойства
                liveColl.LiveSortingProperties.Add(nameof(Sensor.SensorType));
                //
                liveColl.LiveGroupingProperties.Add(nameof(Sensor.SensorType));

            }
            using (view.DeferRefresh())
            {
                view.SortDescriptions.Add(new SortDescription("SensorType.Name", ListSortDirection.Ascending));
                view.GroupDescriptions.Add(new PropertyGroupDescription("SensorType.Name"));
            }
        }
        #endregion
        private void DeleteFromFile(object characteristic)
        {
            if(characteristic is SensorCharacteristic sensorCharacteristic)
            {
                if (File.Exists("SensorMoreData.json"))
                {
                    var file = _json.ReadFromJsonFile<List<AdditionalData>>("SensorMoreData.json");
                    foreach (var item in file)
                    {
                        item.Data.RemoveMany(item.Data.Where(x => x.Parameter == sensorCharacteristic.Title));
                    }
                    _json.WriteToJsonFile("SensorMoreData.json", file);
                }
            }
            if (characteristic is DeviceCharacteristic deviceCharacteristic)
            {
                if (File.Exists("DeviceMoreData.json"))
                {
                    var file = _json.ReadFromJsonFile<List<AdditionalData>>("DeviceMoreData.json");
                    foreach (var item in file)
                    {
                        item.Data.RemoveMany(item.Data.Where(x => x.Parameter == deviceCharacteristic.Title));
                    }
                    _json.WriteToJsonFile("DeviceMoreData.json", file);
                }
            }
        }
        public ICommand DeleteCommand { get; set; }
        public ICommand SaveCommand { get; set; }
        public ICommand ShowCommand { get; set; }
        public ICommand AddImage {  get; set; }
        public ICommand ShowPreviewImage { get; set; }
        public ICommand ShowColorPicker { get; }
        public ICommand AddSensorType { get; }
        public ICommand AddDeviceType { get; }
        public ICommand DeleteNodeTitleType { get; }
        public ICommand UndoCommand { get; }
        public ICommand RedoCommand { get; }
        public ICommand RecordEditCommand { get; }
        public ICommand AddSensorCharacteristic { get; }
        public ICommand SetIsPLC_ForDeviceType { get; }
        public ICommand AddDeviceCharacteristic { get; }
        public ICommand RenameSensorType { get; }
        public ICommand RenameDeviceType { get; }
        public ICommand RenameSensorCharacteristic { get; }
        public ICommand RenameDeviceCharacteristic { get; }
        public ICommand DeleteSensorCharacteristic { get; }
        public ICommand DeleteDeviceCharacteristic { get; }
        public ICommand DeleteDeviceType { get; }
        public ICommand DeleteSensorType { get; }
    }
}
