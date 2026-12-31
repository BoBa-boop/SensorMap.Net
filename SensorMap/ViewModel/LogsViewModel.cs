using CommunityToolkit.Mvvm.Input;
using Microsoft.VisualBasic.Logging;
using ReactiveUI;
using SensorMap.Interfaces;
using SensorMap.Model;
using SensorMap.View;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace SensorMap.ViewModel
{
    public class LogsViewModel:ReactiveObject
    {
        private DbActionLogs? _selectedLog;
        private string _logSearch = "";
        private bool _onlyErrors;
        private ILogEntryService _logService;

        public ObservableCollection<DbActionLogs> Logs => _logService.Logs;

        public bool CanLoadMore => _logService.CanLoadMore;
        public ICollectionView LogsList { get; }

        public string LogSearch
        {
            get => _logSearch;
            set { this.RaiseAndSetIfChanged(ref _logSearch, value); LogsList.Refresh(); }
        }

        public bool OnlyErrors
        {
            get => _onlyErrors;
            set { this.RaiseAndSetIfChanged(ref _onlyErrors, value); LogsList.Refresh(); }
        }
        public DbActionLogs? SelectedLog
        {
            get => _selectedLog;
            set => this.RaiseAndSetIfChanged(ref _selectedLog, value);
        }
        public LogsViewModel(ILogEntryService logService)
        {
            _logService = logService;
            LoadMoreLogs = new RelayCommand(() =>
            {
                _logService.LoadMore();
                this.RaisePropertyChanged(nameof(CanLoadMore));
            });
            LogsList = CollectionViewSource.GetDefaultView(Logs);
            LogsList.Filter = o =>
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
                if (SelectedLog.Kind == DbActionKind.Error && !string.IsNullOrEmpty(SelectedLog.Technical))
                    text += Environment.NewLine + SelectedLog.Technical;
                HandyControl.Controls.MessageBox.Show(text, "Текст лога", System.Windows.MessageBoxButton.OK);
            });
        }

        

        public RelayCommand LoadMoreLogs { get; }
        public RelayCommand CopyLog { get; }
        public RelayCommand ShowFullLog { get; }
    }
}
