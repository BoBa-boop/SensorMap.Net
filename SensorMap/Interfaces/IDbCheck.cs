using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.Interfaces
{
    public enum StepState { Ожидание, Запущен, Успешно, Ошибка }
    public enum FailureKind { None, NeedsMigration, NeedsAppUpdate }
    public record CheckResult(bool Ok, string? Message = null,FailureKind Kind = FailureKind.None);
    public interface IDbCheckService
    {
        string Title { get; }
        Task<CheckResult> RunAsync(string path);
        ObservableCollection<CheckStepVM> Steps { get; }
        int StepIndex { get; }
        string? CheckError { get; }
        bool NeedsMigration { get; }
        string? CheckedPath { get; }
    }
    public class CheckStepVM : ReactiveObject
    {
        private StepState _state;
        private string? _message;

        public CheckStepVM(IDbCheckService check) => Check = check;

        public IDbCheckService Check { get; }
        public string Title => Check.Title;

        public StepState State
        {
            get => _state;
            set => this.RaiseAndSetIfChanged(ref _state, value);
        }

        public string? Message
        {
            get => _message;
            set => this.RaiseAndSetIfChanged(ref _message, value);
        }
    }
}
