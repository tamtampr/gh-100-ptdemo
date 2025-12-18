using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MyApp
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// Example of a practical code-behind with async load, commands, drag/drop and a simple MVVM-ish backing.
    /// </summary>
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        // Simple view-model-like properties in the code-behind for small apps or examples.
        private string _statusMessage = "Ready";
        private bool _isBusy;
        private string _loadedText = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; OnPropertyChanged(nameof(StatusMessage)); }
        }

        public bool IsBusy
        {
            get => _isBusy;
            set { _isBusy = value; OnPropertyChanged(nameof(IsBusy)); }
        }

        public string LoadedText
        {
            get => _loadedText;
            set { _loadedText = value; OnPropertyChanged(nameof(LoadedText)); }
        }

        // Commands the XAML can bind to
        public ICommand OpenFileCommand { get; }
        public ICommand SaveFileCommand { get; }
        public ICommand ReloadCommand { get; }

        private readonly DispatcherTimer _clockTimer;

        public MainWindow()
        {
            InitializeComponent();

            // Set DataContext to self so xaml can bind directly to properties/commands here.
            DataContext = this;

            OpenFileCommand = new RelayCommand(OpenFileExecute, () => !IsBusy);
            SaveFileCommand = new RelayCommand(SaveFileExecute, () => !IsBusy && !string.IsNullOrEmpty(LoadedText));
            ReloadCommand = new RelayCommand(async () => await LoadDataAsync(), () => !IsBusy);

            // Example: a timer that updates the StatusMessage with current time every second (showing use of DispatcherTimer)
            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clockTimer.Tick += (s, e) => StatusMessage = $"Ready — {DateTime.Now:T}";
            _clockTimer.Start();

            // Hook the Loaded event to kick off initial data load asynchronously
            Loaded += async (s, e) => await LoadDataAsync();
        }

        // Example async initialization - simulate I/O or network load
        private async Task LoadDataAsync()
        {
            if (IsBusy) return;

            try
            {
                IsBusy = true;
                UpdateCanExecute();

                StatusMessage = "Loading...";
                // Simulate async work
                await Task.Delay(800);

                // Example: attempt to read an example file if it exists next to exe
                var examplePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "example.txt");
                if (File.Exists(examplePath))
                {
                    LoadedText = await File.ReadAllTextAsync(examplePath);
                    StatusMessage = "Loaded example.txt";
                }
                else
                {
                    LoadedText = "No example file found. Use Open to load a file.";
                    StatusMessage = "Loaded default content";
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"Error: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
                UpdateCanExecute();
            }
        }

        // Command implementations
        private void OpenFileExecute()
        {
            var ofd = new OpenFileDialog
            {
                Title = "Open text file",
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) == true)
            {
                OpenAndLoadFileAsync(ofd.FileName).ConfigureAwait(false);
            }
        }

        private async Task OpenAndLoadFileAsync(string path)
        {
            try
            {
                IsBusy = true;
                UpdateCanExecute();
                StatusMessage = $"Opening {Path.GetFileName(path)}...";

                var text = await File.ReadAllTextAsync(path);
                LoadedText = text;
                StatusMessage = $"Loaded {Path.GetFileName(path)}";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Failed to open file: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
                UpdateCanExecute();
            }
        }

        private void SaveFileExecute()
        {
            var sfd = new SaveFileDialog
            {
                Title = "Save text file",
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
                FileName = "output.txt"
            };

            if (sfd.ShowDialog(this) == true)
            {
                try
                {
                    File.WriteAllText(sfd.FileName, LoadedText);
                    StatusMessage = $"Saved to {Path.GetFileName(sfd.FileName)}";
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Save failed: {ex.Message}";
                }
            }
        }

        // Drag & Drop support for simple file drop onto the window or a target control
        private async void Window_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[]?)e.Data.GetData(DataFormats.FileDrop);
                if (files?.Length > 0)
                {
                    await OpenAndLoadFileAsync(files[0]);
                }
            }
        }

        private void Window_DragOver(object sender, DragEventArgs e)
        {
            // Provide feedback only for files
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;

            e.Handled = true;
        }

        // Example of graceful shutdown with unsaved check
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);

            // If you had a dirty flag you could prompt the user. Here's a simple example:
            if (!string.IsNullOrEmpty(LoadedText) && LoadedText.Contains("unsaved marker"))
            {
                var result = MessageBox.Show(this,
                    "You have unsaved changes. Close anyway?",
                    "Confirm",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true;
                }
            }
        }

        // Helper for INotifyPropertyChanged
        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        // When properties that affect CanExecute change, notify commands
        private void UpdateCanExecute()
        {
            (OpenFileCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (SaveFileCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ReloadCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }

        // Simple RelayCommand implementation suitable for small projects / examples
        private class RelayCommand : ICommand
        {
            private readonly Action _execute;
            private readonly Func<bool>? _canExecute;

            public RelayCommand(Action execute, Func<bool>? canExecute = null)
            {
                _execute = execute ?? throw new ArgumentNullException(nameof(execute));
                _canExecute = canExecute;
            }

            public event EventHandler? CanExecuteChanged;

            public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

            public void Execute(object? parameter) => _execute();

            public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
