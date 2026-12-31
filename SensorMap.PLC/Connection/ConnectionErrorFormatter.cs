using S7.Net;
using System.Net.Sockets;
using System;

namespace SensorMap.PLC.Connection
{
    public static class ConnectionErrorFormatter
    {
        public static string Describe(Exception ex, string host)
        {
            for(var e = ex;e!= null;e = e.InnerException)
            {
                if (e is SocketException socket) return DescribeSocket(socket.SocketErrorCode, host);
                if(e is TimeoutException) return Timeout(host);
                if(e.Message.Contains("TPKT",StringComparison.OrdinalIgnoreCase) || e.GetType().Name.Contains("TPKT",StringComparison.OrdinalIgnoreCase))
                    return $"Контроллер {host} отклонил соединение. Проверьте заданные rack и slot в параметрах";
            }

            if (ex is OperationCanceledException) return Timeout(host);

            if(ex is PlcException plc)
            {
                return plc.ErrorCode switch
                {
                    ErrorCode.IPAddressNotAvailable => $"Адрес {host} недоступен. Проверьте IP-адрес контроллера",
                    ErrorCode.WrongCPU_Type => "Неверная модель CPU. Проверьте тип процессора, rack и slot",
                    ErrorCode.ConnectionError => $"Не удалось подключиться к {host}.Проверьте адрес, rack и slot",
                    _=>"Ошибка обмена с контроллером"
                };
            }

            if (ex is InvalidOperationException) return ex.Message;
            return "Ошибка связи с контролером.";
        }

        private static string DescribeSocket(SocketError socketErrorCode, string host)=>
          socketErrorCode switch 
          {
              SocketError.HostUnreachable or SocketError.NetworkUnreachable =>
                  $"Контроллен {host} недоступен по сети. Проверьте кабель и разрешение доступа к ПЛК",
              SocketError.ConnectionRefused => $"Контроллен {host} отклонил подключение. Проверьте разрешение доступа к ПЛК и адреса.",
              SocketError.TimedOut => Timeout(host),
              SocketError.ConnectionReset or SocketError.ConnectionAborted => $"Связь с контроллером разорвана",
              SocketError.NetworkDown => "Сеть недоступна. Проверьте подключение компьютера",
              _ => $"Ошибка сеть ({socketErrorCode})",
          };

        private static string Timeout(string host) => $"Контроллер {host} не отвечает(истекло время ожидаия)";

    }
}
