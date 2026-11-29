using Microsoft.EntityFrameworkCore;
using SensorMap.Model;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SensorMap.Interfaces
{
    public interface IDataBaseProvider
    {
        Task<CheckResult> RunChecksAsync(string DbPath, IReadOnlyList<IDbCheckService> checks, IProgress<CheckStepVM>? progress = null);
        IReadOnlyList<IDbCheckService> CreateChecks();
        bool ChangeDataBase(string path);
        Task CreateBackupDB(string backupDir);
        Task<(CheckResult,string)> BackupAndMigrateAsync(string backupDir);
    }
}
