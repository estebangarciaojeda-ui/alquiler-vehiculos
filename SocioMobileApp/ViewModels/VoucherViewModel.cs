using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QRCoder;
using SocioMobileApp.Models;

namespace SocioMobileApp.ViewModels;

/// <summary>Voucher con el código real devuelto por el backend y su QR para el check-in.</summary>
public partial class VoucherViewModel : ObservableObject, IQueryAttributable
{
    [ObservableProperty] private ReservaModel? reserva;
    [ObservableProperty] private ImageSource? qr;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("reserva", out var r) && r is JsonElement json) Reserva = new ReservaModel(json);
        else if (query.TryGetValue("reservaModelo", out var m) && m is ReservaModel modelo) Reserva = modelo;
        Qr = Reserva is { Codigo.Length: > 0 } ? GenerarQr(Reserva.Codigo) : null;
    }

    public static ImageSource GenerarQr(string codigoReserva)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode($"BOOKING-RESERVA:{codigoReserva}", QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(datos).GetGraphic(20);
        return ImageSource.FromStream(() => new MemoryStream(png));
    }

    [RelayCommand]
    private Task IrAMisReservasAsync() => Shell.Current.GoToAsync("//catalogo/misreservas");

    [RelayCommand]
    private Task VolverAlCatalogoAsync() => Shell.Current.GoToAsync("//catalogo");
}
