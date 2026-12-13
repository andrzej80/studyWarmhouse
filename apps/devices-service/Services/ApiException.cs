namespace DevicesService.Services;

public class ApiException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;

    public static ApiException BadRequest(string message) => new(400, "bad_request", message);
    public static ApiException DeviceNotFound() => new(404, "device_not_found", "Устройство не найдено");
    public static ApiException CommandNotFound() => new(404, "command_not_found", "Команда не найдена");
}
