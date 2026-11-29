using Microsoft.Data.Sqlite;
using ReactiveUI;
using SensorMap.Interfaces;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.Services
{
    public class DbCheckService : ReactiveObject, IDbCheckService
    {
        private readonly IDataBaseProvider _provider;
        private int _stepIndex = 0;
        private string? _checkError;
        private bool _needsMigration;
        private string? _checkedPath;
        private bool _isNotChecking;
        private bool _isChecking;

        public ObservableCollection<CheckStepVM> Steps { get; }=new();

        public bool IsChecking
        {
            get => _isChecking;
            set
            {
                this.RaiseAndSetIfChanged(ref _isChecking, value);
                this.RaiseAndSetIfChanged(ref _isNotChecking, value);
            }
        }
        public bool IsNotChecking => !_isChecking;
        public int StepIndex
        {
            get=>_stepIndex;
            private set =>this.RaiseAndSetIfChanged(ref _stepIndex, value);
        }

        public bool NeedsMigration
        {
            get=> _needsMigration;
            set=>this.RaiseAndSetIfChanged(ref _needsMigration, value);
        }

        public string? CheckedPath
        {
            get => _checkedPath;
            set=>this.RaiseAndSetIfChanged(ref _checkedPath, value);
        }

        public string? CheckError
        {
            get => _checkError;
            set => this.RaiseAndSetIfChanged(ref _checkError, value);
        }

       

        public DbCheckService(IDataBaseProvider provider)
        {
            _provider = provider;
        }
        public async Task<CheckResult> RunAsync(string path)
        {
            IsChecking = true;
            try
            {
                Steps.Clear();
                CheckError = null;
                NeedsMigration = false;
                StepIndex = 0;
                CheckedPath = path;

                var checks = _provider.CreateChecks();
                foreach (var c in checks)
                    Steps.Add(new CheckStepVM(c));

                var progress = new Progress<CheckProgress>(p =>
                {
                    var step = Steps[p.Index];
                    switch (p.Phase)
                    {
                        case StepState.Запущен:
                            step.State = StepState.Запущен;
                            break;
                        case StepState.Успешно:
                            step.State = StepState.Успешно;
                            StepIndex = p.Index + 1;
                            break;
                        case StepState.Ошибка:
                            step.State = StepState.Ошибка;
                            step.Message = p.Result?.Message;
                            break;
                    }
                });
                var result = await _provider.RunChecksAsync(path,checks,progress);

                if (!result.Ok)
                {
                    CheckError = $"Ошибка: {result.Message}";
                    NeedsMigration = result.Kind == FailureKind.NeedsMigration;
                }
                return result;
            }

            finally
            {
                SqliteConnection.ClearAllPools();
                IsChecking = false;
            }
        }
    }
}
