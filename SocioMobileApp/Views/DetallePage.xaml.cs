using SocioMobileApp.ViewModels;

namespace SocioMobileApp.Views;

public partial class DetallePage : ContentPage
{
    private readonly DetalleViewModel _vm;

    public DetallePage(DetalleViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.AlAparecerAsync();
    }
}
