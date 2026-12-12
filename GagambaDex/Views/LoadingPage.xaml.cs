using GagambaDex.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace GagambaDex.Views;

public partial class LoadingPage : ContentPage
{
	private readonly IServiceProvider _serviceProvider;
	private bool _hasNavigated;

	public LoadingPage(LoadingViewModel viewModel, IServiceProvider serviceProvider)
	{
		InitializeComponent();
		BindingContext = viewModel;
		_serviceProvider = serviceProvider;
		viewModel.InitializationCompleted += OnInitializationCompleted;
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();

		if (BindingContext is LoadingViewModel viewModel
			&& !viewModel.LoadCommand.IsRunning)
		{
			viewModel.LoadCommand.Execute(null);
		}
	}

	private void OnInitializationCompleted(object? sender, EventArgs e)
	{
		if (_hasNavigated)
		{
			return;
		}

		_hasNavigated = true;
		MainThread.BeginInvokeOnMainThread(() =>
		{
			if (Window is not null)
			{
				Window.Page = _serviceProvider.GetRequiredService<GagambaDex.AppShell>();
			}
		});
	}
}
