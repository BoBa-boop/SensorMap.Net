using HandyControl.Controls;
using HandyControl.Data;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using SensorMap.Interfaces;
using SensorMap.Properties;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace SensorMap.Services
{
    public sealed class AuthorizationService(IPasswordHash passwordHash) : ReactiveObject,IAuthorization
    {
        private string messageState = "Введите пароль";
        private static string Normalize(string code) => code.Replace("-", "").Replace(" ", "").ToUpperInvariant();
        [Reactive] public string MessageState
        {
            get => messageState;
            private set => this.RaiseAndSetIfChanged(ref messageState, value);
        }

        public bool IsPasswordSet => !string.IsNullOrEmpty(Settings.Default.EditorPassword);

        public bool Authorization(string password)
        {
            if (passwordHash.Verify(password, Settings.Default.EditorPassword)) return true;
            else
            {
                password = string.Empty;
                MessageState = "Неверный пароль!";
                return false;
            }
        }


        public void ChangePassword(string password)
        {
            Settings.Default.EditorPassword = passwordHash.Hash(password);
            Settings.Default.Save();
            Growl.Warning(new GrowlInfo
            {
                Message = "Изменен пароль для Редактора БД!",
                CancelStr = "Ignore",
                ShowDateTime = false,
                WaitTime = 2
            });
        }
        private string? FindRecoveryHash(string normalized) => (Settings.Default.RecoveryCodes ?? "")
            .Split(";", StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(h => passwordHash.Verify(normalized, h));

        public void ConsumeRecoveryCode(string code)
        {
            var hit = FindRecoveryHash(Normalize(code));
            if (hit is null) return;

            var hashes = (Settings.Default.RecoveryCodes ?? "")
                .Split(";", StringSplitOptions.RemoveEmptyEntries).ToList();
            hashes.Remove(hit);
            Settings.Default.RecoveryCodes = string.Join(";", hashes);
            Settings.Default.Save();
        }

        public int CountRecoveryCode()
        {
            return (Settings.Default.RecoveryCodes ?? "").Split(";", StringSplitOptions.RemoveEmptyEntries).Count();
        }

        public IReadOnlyList<string> GenerateRecoveryCodes()
        {
            var codes = Enumerable.Range(0, 10)
                .Select(_ => Convert.ToHexString(RandomNumberGenerator.GetBytes(6))
                ).ToList();

            var shown = string.Join("\n", codes.Select(c => $"{c[..6]}-{c[6..]}"));
            var res = HandyControl.Controls.MessageBox.Show("Сохраните коды восстановления. Нажмите 'Подтвердить', чтобы " +
                "скопировать коды. Каждый действует один раз:\n\n" + shown, "Коды восстановления");
            if (res == MessageBoxResult.OK) System.Windows.Clipboard.SetText(shown);

            Settings.Default.RecoveryCodes = string.Join(";", codes.Select(passwordHash.Hash));
            Settings.Default.Save();
            return codes;
        }

        public bool VerifyRecoveryCode(string code) => FindRecoveryHash(Normalize(code)) != null;
    }
}
