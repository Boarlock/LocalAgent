using LocalAgent.Core;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LocalAgent.App;

public partial class MainPage : ContentPage, INotifyPropertyChanged {

    private string _status = "Not loaded";
    private bool _isLoading;
    private ModelLoader? _loader;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Status {

        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public bool IsLoading {

        get => _isLoading;
        private set {

            if (SetProperty(ref _isLoading, value))
                OnPropertyChanged(nameof(IsNotLoading));
        }
    }

    public bool IsNotLoading => !IsLoading;

	public MainPage() {

		InitializeComponent();

        BindingContext = this;
	}

    public async void OnLoadModel(object? sender, EventArgs e) {
        if (IsLoading)
            return;

        IsLoading = true;
        Status = "Loading model…";

        try {

            _loader?.Dispose();
            _loader = new ModelLoader();
            await _loader.LoadModel();
            Status = _loader.IsLoaded ? "Loaded successfully" : "Model load failed.";
        }
        catch (Exception ex) {

            Status = $"Load failed: {ex.Message}";
        }
        finally {

            IsLoading = false;
        }
    }

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null) {

        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
