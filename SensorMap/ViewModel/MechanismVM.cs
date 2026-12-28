using CommunityToolkit.Mvvm.Input;
using DynamicData;
using HandyControl.Controls;
using HandyControl.Data;
using Microsoft.EntityFrameworkCore;
using NLog;
using ReactiveUI;
using SensorMap.Commands.SensorCommands;
using SensorMap.Interfaces;
using SensorMap.Logging;
using SensorMap.Model;
using SensorMap.PLC.Polling;
using SensorMap.PLC.Addressing;
using SensorMap.PLC.Connection;
using SensorMap.PLC.Drivers.S7;
using SensorMap.Services;
using SensorMap.View;
using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using DragDropEffects = System.Windows.DragDropEffects;
using SensorMap.PLC.Signals;

namespace SensorMap.ViewModel
{
    /// <summary>
    /// ПУСТОЙ Mechanisms у секторов
    /// </summary>
    public class MechanismVM : ReactiveObject, IActivatableViewModel
    {
        private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
        private IAppDbContextFactory _appDbContextFactory;
        private readonly IDataService _service;
        private ITempImage _imgControl;
        private readonly IFileManagment _fileManagment;
        private Sector? currentSector; 
        private Mechanism? currentMech;
        private Sensor? _curSensor;
        private bool isEditMode;
        private bool _isShowSensors;
        private bool _hasChanges;
        private readonly Dictionary<int, UndoRedoStack> _undoRedoStacks = new();
        private IDisposable? _undoSub;
        private IDisposable? _redoSub;
        private Sensor? _curDevice;
        private MapObject? _selectMapObject;
        private ObservableCollection<Device>? devicesList;
        private ObservableCollection<Sensor>? sensorsList;
        private ObservableCollection<SensorType>? sensorTypes1;
        private TreeViewCollection<DeviceType, Device>? devices;
        private TreeViewCollection<SensorType, Sensor>? sensors;
        private ObservableCollection<Sector>? sectors = new();
        /// <summary>Адрес → объекты карты, которые его показывают (на один адрес может быть несколько).</summary>
        private Dictionary<SignalAddress, List<MapObject>> _signalMap = new();
        #region Props
        private UndoRedoStack CurrentStack
        {
            get
            {
                if (CurrentMech == null) return null!;
                if (!_undoRedoStacks.ContainsKey(CurrentMech.Id))
                    _undoRedoStacks[CurrentMech.Id] = new UndoRedoStack();
                return _undoRedoStacks[CurrentMech.Id];
            }
        }

         public bool IsEditMode { get => isEditMode; set { this.RaiseAndSetIfChanged(ref isEditMode, value); } }
         public INavigation? Navigation { get; set; }
        /// <summary>
        /// Переменная хранит значение из TreeView выбранного участка
        /// </summary>
         public Sector? CurrentSector
        {
            get => currentSector;
            set
            {
                if (value != null)
                {
                    this.RaiseAndSetIfChanged(ref currentSector, value);
                    currentSector = value;
                }
            }

        }
        /// <summary>
         /// Переменная хранит значение из TreeView выбранной механизации
         /// </summary>
         public Mechanism? CurrentMech
        {
            get => currentMech;
            set
            {
                if (value != null)
                {
                    using (var dbContext = _appDbContextFactory.CreateDbContext())
                    {
                        if (value?.MapObjects?.Count() == 0)
                            value.MapObjects.AddRange(dbContext.MapObjects.Where(x => x.MechanismId == value.Id).AsNoTracking()
                                .Include(x => ((DeviceAssignment)x).Device).ThenInclude(x => x.DeviceType).Include(x => ((SensorAssignments)x).Sensor)
                                .ThenInclude(x => x.SensorType).AsSplitQuery().ToList());
                        if (value?.Files?.Count() == 0)
                        {
                            value.Files.AddRange(dbContext.HelpfulFiles.Where(x => x.MechanismId == value.Id).AsNoTracking());
                        }
                    }
                    this.RaiseAndSetIfChanged(ref currentMech, value);
                    SubscribeToCurrentStack();
                }
            }
        }
        /// <summary>
         /// Переменная хранит значение из TreeView выбранного датчика
         /// </summary>
         public Sensor CurrentSensor
        {
            get => _curSensor;
            set
            {
                this.RaiseAndSetIfChanged(ref _curSensor, value);
            }
        }
        
        public Sensor CurrentDevice
        {
            get => _curDevice;
            set
            {
                this.RaiseAndSetIfChanged(ref _curDevice, value);
            }
        }
        /// <summary>
        /// Объект (датчик или устройство) выбранный на карте или из списка
        /// </summary>
         public MapObject SelectedMapObject
        {
            get { return _selectMapObject; }
            set { this.RaiseAndSetIfChanged(ref _selectMapObject, value); }
        }

         public bool CanUndo => CurrentStack?.CanUndo ?? false;
         public bool CanRedo => CurrentStack?.CanRedo ?? false;
         public bool IsShowSensors
        {
            get => _isShowSensors;
            set
            {
                _isShowSensors = value; this.RaiseAndSetIfChanged(ref _isShowSensors, value);
            }
        }
         public bool HasChanges
        {
            get { return _hasChanges; }
            set
            {
                this.RaiseAndSetIfChanged(ref _hasChanges, value);
            }
        }
         public ObservableCollection<Sector>? Sectors
        {
            get { return sectors; }
            set
            {
                this.RaiseAndSetIfChanged(ref sectors, value);
            }
        } 
         public ObservableCollection<SensorType>? SensorTypes 
        {
            get { return sensorTypes1; }
            set
            {
                this.RaiseAndSetIfChanged(ref sensorTypes1, value);
            }
        }
         public TreeViewCollection<DeviceType, Device> Devices 
        {
            get { return devices; }
            set
            {
                this.RaiseAndSetIfChanged(ref devices, value);
            }
        }
         public TreeViewCollection<SensorType, Sensor>? Sensors 
        {
            get { return sensors; }
            set
            {
                this.RaiseAndSetIfChanged(ref sensors, value);
            }
        }
         private ObservableCollection<Sensor>? SensorsList 
        {
            get { return sensorsList; }
            set
            {
                this.RaiseAndSetIfChanged(ref sensorsList, value);
            }
        }
         private ObservableCollection<Device>? DevicesList 
        {
            get { return devicesList; }
            set
            {
                this.RaiseAndSetIfChanged(ref devicesList, value);
            }
        }
        #endregion
        #region PLC_Connection
        private readonly PlcConnectionService _plc = new();
        private int _pollIntervalMs = 500;

        public PlcConnectionService Plc => _plc;

        /// <summary>Скорость опроса, мс. В БД не хранится. Только целые значения в пределах лимитов.</summary>
        public int PollIntervalMs
        {
            get => _pollIntervalMs;
            set => this.RaiseAndSetIfChanged(ref _pollIntervalMs, Math.Clamp(value,
                (int)PollingLimits.MinLimit.TotalMilliseconds,
                (int)PollingLimits.MaxLimit.TotalMilliseconds));
        }

        /// <summary>Слайдер и параметры доступны, пока нет активного подключения.</summary>
        public bool IsPlcIdle => Plc.State is PlcLinkState.Disconnected or PlcLinkState.Error;

        public string PlcStatusText => Plc.State switch
        {
            PlcLinkState.Connecting => "Подключение…",
            PlcLinkState.Connected => "Подключено",
            PlcLinkState.Error => string.IsNullOrEmpty(Plc.LastError) ? "Ошибка связи" : $"Ошибка: {Plc.LastError}",
            _ => "Не подключено"
        };

        public ReactiveCommand<Unit, Unit> ConnectCommand { get; }
        public ReactiveCommand<Unit, Unit> DisconnectCommand { get; }
        public ReactiveCommand<Unit, Unit> OpenConnectionSettingsCommand { get; }
        #endregion
        public MechanismVM( IDataService service, INavigation _nav,
            IAppDbContextFactory appDbContextFactory, ITempImage imageControl,
            IFileManagment fileManagment,
            Mechanism? curMechanism = null )
        {
            Navigation = _nav;
            _service = service;
            _imgControl = imageControl;
            _appDbContextFactory = appDbContextFactory;
            _fileManagment = fileManagment;
            

            NavigateToSectors = new RelayCommand(() => Navigation.NavigateTo<SectorsVM>());
            
            AddSensorToMap = new RelayCommand<object>((obj) =>
            {
                if (obj is Sensor sensor)
                {
                    SensorAssignments sensorAssignments = new SensorAssignments()
                    {
                        SensorId = sensor.Id,
                        Sensor = sensor,
                        MechanismId = CurrentMech!.Id,
                        Mechanism = CurrentMech,
                        Width = 30,
                        Height = 30
                    };
                    CurrentMech.MapObjects!.Add(sensorAssignments);
                }
                if (obj is Device device)
                {
                    DeviceAssignment deviceAssignment = new DeviceAssignment()
                    {
                        DeviceId = device.Id,
                        Device = device,
                        MechanismId = CurrentMech!.Id,
                        Mechanism = CurrentMech,
                        Width = 50,
                        Height = 30,
                        Description = device.Name
                    };
                    CurrentMech.MapObjects!.Add(deviceAssignment);
                }
                if (obj is AddSensor command)
                {
                    //Выполнение команды "Добавить"
                    CurrentStack?.Do(command);
                }
            }, (obj) =>
            { 
                if (obj is Sensor sensor)
                    return CanExecuteAddSensor(sensor);
                return false; 
            });
            DeleteSensorCommand = new RelayCommand<object[]>((obj) => 
            {
                if (obj!=null && obj[0] is RemoveSensor command && obj[1] is List<IMapElement> objects)
                {
                    CurrentStack?.Do(command);
                    HasChanges = true;
                }
            });
            DragSensorCommand = new RelayCommand<object>((obj) =>
            {
                if(obj is TextBlock tb)
                    if (tb.DataContext is TreeNode<Sensor> node)
                    {
                            SensorAssignments sensorAssignments = new SensorAssignments()
                            {
                                SensorId = node.Data.Id,
                                Sensor = node.Data,
                                MechanismId = CurrentMech.Id,
                                Mechanism = CurrentMech,
                                Width = 30,
                                Height = 30
                            };

                            DragDrop.DoDragDrop(obj as TextBlock, new DataObject(DataFormats.Serializable, sensorAssignments), DragDropEffects.Copy);
                    }
            }, (obj) => 
            {
                if (obj is TextBlock tb)
                    if (tb.DataContext is TreeNode<Sensor> node)
                        return CanExecuteAddSensor(node);
                return false;
            });
            DragDeviceCommand = new RelayCommand<object>((obj) =>
            {
                if (obj is TextBlock tb)
                    if (tb.DataContext is TreeNode<Device> device)
                    {
                        DeviceAssignment deviceAssignment = new DeviceAssignment()
                        {
                            DeviceId = device.Data.Id,
                            Device = device.Data,
                            MechanismId = CurrentMech.Id,
                            Mechanism = CurrentMech,
                            Width = 50,
                            Height = 30,
                            Description = device.Name
                        };
                        DragDrop.DoDragDrop(obj as TextBlock, new DataObject(DataFormats.Serializable, deviceAssignment), DragDropEffects.Copy);
                    }
            }, (obj) =>
            {
                if (obj is TextBlock tb)
                    if (tb.DataContext is TreeNode<Device> device)
                        return CanExecuteAddDevice(device);
                return false;
            });
            SaveCommand = new RelayCommand(Save);
            ShowSensorMechanism = new RelayCommand<Mechanism>((curMech)=>
            {
                if (CurrentMech!=null)
                {
                    MechanismSensorsWindow window = new MechanismSensorsWindow();
                    MechSensorsVM mechSensorsVM = new MechSensorsVM(_imgControl,CurrentMech,SensorsList,DevicesList);
                    window.DataContext = mechSensorsVM;
                    mechSensorsVM.IsEditMode = IsEditMode;
                    mechSensorsVM.WhenAnyValue(x => x.SelectedMapObject).BindTo(this, x => x.SelectedMapObject);
                    window.ShowDialog();
                    if(mechSensorsVM.HasChanges) HasChanges=true;

                }
            }, (curMech) => { return curMech != null && curMech.MapObjects!=null && curMech.MapObjects.Count>0; });
            ShowScheme = new RelayCommand<Mechanism>((mech) =>
            {
                if (mech == null) return;
                FilesWindow fsWindow = new FilesWindow();
                var dc = new FilesWindowVM(_fileManagment, _imgControl, mech.Files,mech);
                fsWindow.DataContext = dc;
                dc.IsEditMode = IsEditMode;
                mech.IsModified = true;
                fsWindow.ShowDialog();
                HasChanges = dc.HasChanges ? true : HasChanges;
            },(obj) => 
            {
                if (obj == null) return false;
                else return true;
            });

            #region PLC_Connection
            var plcState = _plc.WhenAnyValue(x => x.State);
            var isIdle = plcState.Select(s => s is PlcLinkState.Disconnected or PlcLinkState.Error);
            var isLinked = plcState.Select(s => s is PlcLinkState.Connected or PlcLinkState.Connecting);

            ConnectCommand = ReactiveCommand.CreateFromTask(ConnectToPlcAsync,
                isIdle.CombineLatest(this.WhenAnyValue(x => x.CurrentMech), (idle, mech) => idle && mech != null));
            DisconnectCommand = ReactiveCommand.CreateFromTask(() => _plc.DisconnectAsync(), isLinked);
            OpenConnectionSettingsCommand = ReactiveCommand.Create(OpenConnectionSettings, isIdle.CombineLatest(this.WhenAnyValue(x => x.CurrentMech), (idle, mech) => idle && mech != null));

            _plc.WhenAnyValue(x => x.State, x => x.LastError).Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(IsPlcIdle));
                this.RaisePropertyChanged(nameof(PlcStatusText));
            });
            #endregion

            UndoCommand = new RelayCommand(() => CurrentStack?.Undo());
            RedoCommand = new RelayCommand(() => CurrentStack?.Redo());
            TransformSensorCommand = new RelayCommand<object>((obj) => 
            {
                if (obj is TransformationSensors command)
                {
                    CurrentStack?.Do(command);
                }
            });
            this.WhenActivated(disposables =>
            {
                this.WhenAnyValue(x => x.CurrentMech)
                .Skip(1)
                .Subscribe(async mech => await _plc.DisconnectAsync())
                .DisposeWith(disposables);

                _plc.WhenAnyValue(x => x.State)
                .Subscribe(OnPlcStateChanged)
                .DisposeWith(disposables);

                _plc.Values
                    .ObserveOn(RxApp.MainThreadScheduler) 
                    .Subscribe(OnPlcValues)
                    .DisposeWith(disposables);

                _service.WhenAnyValue(x => x.IsEditMode)
                    .BindTo(this, x => x.IsEditMode)
                    .DisposeWith(disposables);
                this.WhenAnyValue(x => x.CurrentSector)
                    .Subscribe(curSector =>
                    {
                        if (curSector != null)
                            using (var dbContext = _appDbContextFactory.CreateDbContext())
                            {
                                if (curSector.Mechanisms?.Count() == 0)
                                    curSector.Mechanisms?.AddRange(dbContext.Mechanisms.Where(x => x.SectorID == curSector.Id).AsNoTracking()
                                        .Select(x => new Mechanism()
                                        {
                                            Name = x.Name,
                                            SectorID = x.SectorID,
                                            Id = x.Id,
                                            Image = x.Image,
                                            DeviceID = x.DeviceID,
                                            Protocol = x.Protocol,
                                            Host = x.Host,
                                            ConnectionParametersJson = x.ConnectionParametersJson,
                                        }).ToList());
                            }
                    })
                    .DisposeWith(disposables);
                using (var dbContext = _appDbContextFactory.CreateDbContext())
                {
                    GetDataFromDB(dbContext);
                }
                Disposable.Create(() =>
                {
                    Sensors = null;
                    Devices = null;
                    SensorsList?.Clear();
                    DevicesList?.Clear();
                    SensorTypes?.Clear(); 
                    Sectors?.Clear();
                    _undoRedoStacks?.Clear();
                    _ = _plc.DisconnectAsync();
                    ResetIndication();
                }).DisposeWith(disposables);

                var transferDataSector = curMechanism?.SectorID ?? _service.CurrentSector_Global?.Id;
                if (transferDataSector != null && Sectors != null && Sectors.Count() > 0)
                {
                    CurrentSector = Sectors.Where(x => x.Id == transferDataSector).FirstOrDefault();
                    if (curMechanism != null && CurrentSector != null)
                    {
                        CurrentMech = CurrentSector?.Mechanisms?.Where(x => x.Id == curMechanism.Id).FirstOrDefault();
                    }
                }
            });
        }

        #region PLC_Connection
        private void OpenConnectionSettings()
        {
            if (CurrentMech == null) return;

            var vm = new ConnectionSettingsVM(CurrentMech);
            var window = new ConnectionSettingsWindow { DataContext = vm };

            if (window.ShowDialog() != true || !vm.IsChanged) return;

            vm.ApplyTo(CurrentMech);
            CurrentMech.IsModified = true;   // Save() запишет Protocol, Host и ConnectionParametersJson
            HasChanges = true;
        }

        private async Task ConnectToPlcAsync()
        {
            var mech = CurrentMech!;

            if (string.IsNullOrWhiteSpace(mech.Host))
            {
                Growl.Warning("Не указан адрес контроллера. Откройте «Параметры подключения».");
                return;
            }

            // Проверяем параметры S7 заранее, чтобы показать понятную ошибку, а не бесконечные попытки
            var protocol = string.IsNullOrWhiteSpace(mech.Protocol) ? "S7" : mech.Protocol!;
            if (protocol.Equals("S7", StringComparison.OrdinalIgnoreCase))
            {
                var check = new ConnectionSettings { Protocol = protocol, Host = mech.Host!, Parameters = mech.ConnectionParameters };
                if (!S7ConnectionOptions.TryCreate(check, out _, out var error))
                {
                    Growl.Warning(error ?? "Некорректные параметры подключения.");
                    return;
                }
            }

            var map = BuildSignalMap(mech, out int badCount);
            if (badCount > 0) Growl.Warning($"Адресов с ошибкой: {badCount}. Они читаться не будут.");
            if (map.Count == 0)
            {
                Growl.Warning("На схеме нет датчиков и устройств с корректным адресом.");
                return;
            }

            ResetIndication();      // сбросить цвета прошлого подключения
            _signalMap = map;

            try
            {
                await _plc.ConnectAsync(mech, TimeSpan.FromMilliseconds(PollIntervalMs), map.Keys.ToList());
            }
            catch (Exception ex)
            {
                ResetIndication();
                Logger.Error(ex, "Ошибка подключения к ПЛК");
                Growl.Error("Не удалось запустить опрос: " + ex.Message);
            }
        }
        private void ResetIndication() => SetIndication(SignalIndication.None);

        private void SetIndication(SignalIndication value)
        {
            foreach (var list in _signalMap.Values)
                foreach (var obj in list)
                    obj.Indication = value;
        }

        private static Dictionary<SignalAddress, List<MapObject>> BuildSignalMap(Mechanism mech, out int badCount)
        {
            var map = new Dictionary<SignalAddress, List<MapObject>>();
            badCount = 0;

            foreach (var obj in mech.MapObjects ?? Enumerable.Empty<MapObject>())
            {
                (string? text, MemoryArea area) = obj switch
                {
                    SensorAssignments s => (s.Address, MemoryArea.Input),
                    DeviceAssignment d => (d.Address, MemoryArea.Output),
                    _ => (null, MemoryArea.Input)
                };

                if (string.IsNullOrWhiteSpace(text)) continue;   // адрес не задан: не ошибка

                if (!SignalAddressParser.TryParse(text, area, out var address, out _))
                {
                    badCount++;
                    continue;
                }

                // PEW/PAW пока не читаем: такие объекты остаются в заданном цвете
                if (address.Area is MemoryArea.PeripheryInput or MemoryArea.PeripheryOutput) continue;

                if (!map.TryGetValue(address, out var list)) map[address] = list = new List<MapObject>();
                list.Add(obj);
            }
            return map;
        }
        /// <summary>Состояние связи: нет связи — серый, отключили — заданные цвета.</summary>
        private void OnPlcStateChanged(PlcLinkState state)
        {
            switch (state)
            {
                case PlcLinkState.Connecting:
                case PlcLinkState.Error:
                    SetIndication(SignalIndication.Off);   // ждём данные или связь потеряна
                    break;
                case PlcLinkState.Disconnected:
                    ResetIndication();
                    break;
                    // Connected: цвета выставят значения из OnPlcValues
            }
        }

        private void OnPlcValues(IReadOnlyList<SignalValue> values)
        {
            // Запоздавшие значения после потери связи или отключения не должны перекрасить карту
            if (_plc.State != PlcLinkState.Connected) return;

            foreach (var value in values)
            {
                if (!_signalMap.TryGetValue(value.Address, out var objects)) continue;
                var indication = ToIndication(value);
                foreach (var obj in objects) obj.Indication = indication;
            }
        }

        private static SignalIndication ToIndication(SignalValue value)
        {
            if (value.Quality != SignalQuality.Good || value.Value is null) return SignalIndication.Off;

            return value.Value switch
            {
                bool b => b ? SignalIndication.On : SignalIndication.Off,
                // байт, слово, двойное слово: считаем включённым при ненулевом значении
                _ => Convert.ToInt64(value.Value) != 0 ? SignalIndication.On : SignalIndication.Off
            };
        }
        #endregion
        private async void Save()
        {
            bool hasAnySuccess = false;
            //Механизм изменен. Сейчас,в этом окне, изменяется только при добавление\удаление файла.
            //Поэтому сделано CurrentValues.SetValues(mechanism) для файлов, а не механизации

            var modifiedMechanisms = (CurrentSector?.Mechanisms ?? Enumerable.Empty<Mechanism>())
                .Where(x => x.IsModified)
                .ToList();
            var changedIds = modifiedMechanisms.Select(x => x.Id).ToList();
            
            if (modifiedMechanisms.Count > 0)
            {
                using (var dbC = _appDbContextFactory.CreateDbContext())
                {
                    List<Mechanism> currentMechObjects = dbC.Mechanisms
                                                               .Where(x => changedIds.Contains(x.Id))
                                                               .ToList();
                    foreach (var mechanism in modifiedMechanisms)
                    {
                        Mechanism? originalObj = currentMechObjects
                       .FirstOrDefault(x => x.Id == mechanism.Id);
                        if (originalObj != null)
                        {
                            originalObj.Files = new(dbC.HelpfulFiles.Where(x => originalObj.Id == x.MechanismId).ToList());
                            // 1. Обновляем скалярные свойства механизма
                            dbC.Entry(originalObj).CurrentValues.SetValues(mechanism);

                            // 2. Синхронизируем коллекцию файлов
                            var originalFilesDict = originalObj.Files;
                            var incomingFilesDict = mechanism.Files;

                            // Удаление: файлы, которые были в БД, но отсутствуют в новом списке
                            var filesToDelete = originalFilesDict.Select(x=>x.Id).Except(incomingFilesDict.Select(x=>x.Id)).ToList();
                            if(filesToDelete.Count>0)
                                dbC.HelpfulFiles.RemoveRange(dbC.HelpfulFiles.Where(f=>filesToDelete.Contains(f.Id)));

                            // Добавление
                            foreach (var incomingFile in mechanism.Files)
                            {
                                if (originalFilesDict.FirstOrDefault(x=> incomingFile.NameFile==x.NameFile)==null)
                                {
                                    originalObj.Files.Add(incomingFile);
                                }
                            }
                        }
                        mechanism.IsModified = false;
                    }
                    int affectedRows = await dbC.SaveChangesAsync();
                    hasAnySuccess = affectedRows > 0;
                }
            }
            //Проверка изменение координат устройств
            try
            {
                bool coordsSaved = SaveCoordinates();
                hasAnySuccess = hasAnySuccess || coordsSaved;
            }
            catch(Exception ex)
            {
                var reason = SaveErrorExplainer.Explain(ex);
                Logger.Error($"Ошибка при сохранение. Причина {reason}");
            }
            if (hasAnySuccess)
            { 
                HasChanges = false; Growl.Success("Данные сохранены"); 
            }
            else { Growl.Info("Нет изменений для сохранения в БД"); }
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
                    HasChanges = CanUndo;
                });
            _redoSub = stack.WhenAnyValue(x => x.CanRedo)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(CanRedo)));
            this.RaisePropertyChanged(nameof(CanUndo));
            this.RaisePropertyChanged(nameof(CanRedo));
        }

        private async void GetDataFromDB(EF.AppDBContext _dbContext)
        {
            var querySector = await _dbContext.Sectors.AsNoTracking().Select(x => new Sector() { Id = x.Id, Name = x.Name }).ToListAsync();

            var queryTypes = await _dbContext.SensorTypes.AsNoTracking().Select(x => new SensorType() { Id = x.Id, Name = x.Name }).ToListAsync();
            var queryDevice = await _dbContext.Devices.AsNoTracking()
                .Select(x => new Device() { Id = x.Id, Image = x.Image, Name = x.Name, DeviceTypeId = x.DeviceTypeId, DeviceType = x.DeviceType }).ToListAsync();
            var querySensors = await _dbContext.Sensors.AsNoTracking()
                .Select(x => new Sensor() { Id = x.Id, Image = x.Image, Name = x.Name, SensorTypeID = x.SensorTypeID, SensorType = x.SensorType }).ToListAsync();
            var queryDevTypes = await _dbContext.DeviceTypes.AsNoTracking().Select(x => new DeviceType() { Id = x.Id, Name = x.Name }).ToListAsync();

            SensorTypes = new ObservableCollection<SensorType>(queryTypes);
            SensorsList = new ObservableCollection<Sensor>(querySensors);
            DevicesList = new ObservableCollection<Device>(queryDevice);

            Func<SensorType, Sensor, bool> filter = (type, sensor) => sensor.SensorTypeID == type.Id; 
            Sensors = new TreeViewCollection<SensorType, Sensor>("Name", SensorTypes, sensorsList, filter);
            Func<DeviceType, Device, bool> filter2 = (type, devce) => devce.DeviceTypeId == type.Id; 
            Devices = new TreeViewCollection<DeviceType, Device>("Name", new ObservableCollection<DeviceType>(queryDevTypes), devicesList, filter2);
            //Sensors = new TreeViewCollection<SensorType, Sensor>("Name", sensorTypes, SensorsList, filter);
            //Devices = new TreeViewCollection<DeviceType, Device>("Name", new(queryDevTypes), new(queryDevice), filter2);
            Sectors = new ObservableCollection<Sector>(querySector);
        }

        private bool CanExecuteAddSensor(object selectedSensor)
        {
            if (selectedSensor == null) return false;
            if (CurrentMech == null||CurrentMech.Image==null)
            {
                Growl.Error(new GrowlInfo
                {
                    Message = $"Необходимо выбрать механизацию!",
                    CancelStr = "Ignore",
                    ShowDateTime = false,
                    Type = InfoType.Error,
                    WaitTime = 2
                });
                return false;
            }
            else if (CurrentMech.DeviceID == 0)
            {
                Growl.Error(new GrowlInfo
                {
                    Message = $"Необходимо добавить PLC к механизации",
                    CancelStr = "Ignore",
                    ShowDateTime = false,
                    Type = InfoType.Error,
                    WaitTime = 2
                });
                return false;
            }
            else return true;
        }
        private bool CanExecuteAddDevice(object selectedDevice)
        {
            if (selectedDevice == null) return false;
            if (CurrentMech == null || CurrentMech.Image == null)
            {
                Growl.Error(new GrowlInfo
                {
                    Message = $"Необходимо выбрать механизацию!",
                    CancelStr = "Ignore",
                    ShowDateTime = false,
                    Type = InfoType.Error,
                    WaitTime = 2
                });
                return false;
            }
            return true;
        }
        private bool SaveCoordinates()
        {
            using (var dbContext = _appDbContextFactory.CreateDbContext())
            {
                if (CurrentMech?.MapObjects == null) return false;

                var changedMapObjects = CurrentMech.MapObjects
                       .Where(x => x.IsModified || x.IsNew || x.ToDelete).ToList();
                if (!changedMapObjects.Any())
                {
                    return false;
                }
                var changedIds = changedMapObjects.Select(x => x.Id).ToList();
                List<MapObject> currentMapObjects = dbContext.MapObjects
                                                                   .Where(x => changedIds.Contains(x.Id))
                                                                   .ToList();

                int changesCount = 0;

                foreach (var mapObj in changedMapObjects)
                {
                    if (!IsValidData(mapObj)) continue; 
                    
                    MapObject? originalObj = currentMapObjects
                        .FirstOrDefault(x => x.Id == mapObj.Id);

                    if (mapObj.ToDelete)
                    {
                        if (originalObj != null)
                        {
                            dbContext.Entry(originalObj).State = EntityState.Deleted;
                        }
                        changesCount++;
                        CurrentMech.MapObjects.Remove(mapObj);
                    }
                    else if (mapObj.IsNew || mapObj.Id == 0)
                    {
                        var temp = mapObj;
                        temp.Id = 0;
                        dbContext.Entry(temp).State = EntityState.Added;
                        changesCount++;
                    }
                    else if (mapObj.IsModified)
                    {
                        if (originalObj != null)
                        {
                            dbContext.Entry(originalObj).CurrentValues.SetValues(mapObj);
                            changesCount++;
                        }
                    }
                }

                if (changesCount > 0)
                {
                    try
                    {
                        int rows =  dbContext.SaveChanges();
                        foreach (var item in changedMapObjects)
                        {
                            item.IsNew = false;
                            item.IsModified = false;
                            item.ToDelete = false;
                        }
                        if (rows > 0) return true;
                        else
                        {
                            Growl.Info("Выполнено изменение не затронувшее данные в БД");
                            HasChanges = false;
                        }

                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex,ex.Message);
                        return false;
                    }
                }
                return false;
            }
        }

        private bool IsValidData(MapObject sensor)
        {
            if(sensor.Width <=10 || sensor.Height <=10) return false;
            if(sensor.X <0 || sensor.Y <0) return false;
            return true;
        }
        public ICommand ShowSensorMechanism { get; }
        public ICommand ShowScheme { get; }
        public ICommand NavigateToSectors { get; }

        /// <summary>
        /// Команда добавления датчика на карту. Формируются данные нового датчика, добавляются в коллекцию
        /// и обрабатывает событие добавления для создания визуального CustomSensor
        /// </summary>
        public ICommand AddSensorToMap { get; }

        /// <summary>
        /// Команда удаления датчика. Команда приходит от CustomSensor в SensorDragDrop.
        /// Происходит удаление из коллекции и Canvas
        /// </summary>
        public ICommand DeleteSensorCommand { get; }
        public ICommand TransformSensorCommand { get; }
        public ICommand DragSensorCommand { get; }
        public ICommand DragDeviceCommand { get; }
        public ICommand UndoCommand { get; }
        public ICommand RedoCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand SetCurrentSensorCommand { get; }

        public ViewModelActivator Activator { get; } = new ViewModelActivator();
    }
}
