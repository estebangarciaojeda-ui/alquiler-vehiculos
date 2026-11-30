using SocioMobileApp.ViewModels;

namespace SocioMobileApp.Views;

public partial class MisReservasPage : ContentPage
{
    private readonly MisReservasViewModel _vm;

    public MisReservasPage(MisReservasViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.IniciarAsync(Dispatcher);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _vm.Detener();
    }
}
