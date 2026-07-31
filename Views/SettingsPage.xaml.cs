using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using DupeGuruWinUI.Core;

namespace DupeGuruWinUI.Views
{
    public sealed partial class SettingsPage : Page
    {
        private bool _isInitializing = true;

        public SettingsPage()
        {
            this.InitializeComponent();
            LoadSettingsToUI();
        }

        private void LoadSettingsToUI()
        {
            _isInitializing = true;

            var settings = AppSettings.Load();
            
            ModeComboBox.SelectedIndex = (int)settings.DefaultScanMode;
            ScanTypeComboBox.SelectedIndex = (int)settings.DefaultScanType;
            
            MatchSlider.Value = settings.DefaultMinMatchPercentage;
            MatchValueText.Text = settings.DefaultMinMatchPercentage.ToString();

            MaxCacheSlider.Value = settings.MaxRecentFolders;
            MaxCacheValueText.Text = settings.MaxRecentFolders.ToString();

            MoveProjectsCheckBox.IsChecked = settings.MoveCodeProjectsAsWhole;
            StructureCheckBox.IsChecked = settings.StructureDestination;

            ExclusionsTextBox.Text = settings.GlobalExclusions;
            ThemeComboBox.SelectedIndex = settings.AppTheme;

            _isInitializing = false;
        }

        private void SaveSettingsFromUI()
        {
            if (_isInitializing) return;

            var settings = AppSettings.Load();
            
            settings.DefaultScanMode = (ScanMode)ModeComboBox.SelectedIndex;
            settings.DefaultScanType = (ScanType)ScanTypeComboBox.SelectedIndex;
            settings.DefaultMinMatchPercentage = (int)MatchSlider.Value;
            settings.MaxRecentFolders = (int)MaxCacheSlider.Value;
            settings.MoveCodeProjectsAsWhole = MoveProjectsCheckBox.IsChecked ?? false;
            settings.StructureDestination = StructureCheckBox.IsChecked ?? false;
            settings.GlobalExclusions = ExclusionsTextBox.Text;
            settings.AppTheme = ThemeComboBox.SelectedIndex;
            
            settings.Save();
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            if (Frame.CanGoBack)
            {
                Frame.GoBack();
            }
        }

        private void Mode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            SaveSettingsFromUI();
        }

        private void ScanType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            SaveSettingsFromUI();
        }

        private void MatchSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (MatchValueText != null)
            {
                MatchValueText.Text = ((int)e.NewValue).ToString();
            }
            SaveSettingsFromUI();
        }

        private void MaxCacheSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            if (MaxCacheValueText != null)
            {
                MaxCacheValueText.Text = ((int)e.NewValue).ToString();
            }
            SaveSettingsFromUI();
        }

        private async void ClearCache_Click(object sender, RoutedEventArgs e)
        {
            var settings = AppSettings.Load();
            settings.RecentFolders.Clear();
            settings.Save();

            var dialog = new ContentDialog
            {
                Title = "Cache Cleared",
                Content = "The recent folders cache has been successfully cleared.",
                CloseButtonText = "OK",
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }

        private void Advanced_CheckedChanged(object sender, RoutedEventArgs e)
        {
            SaveSettingsFromUI();
        }

        private void Exclusions_TextChanged(object sender, TextChangedEventArgs e)
        {
            SaveSettingsFromUI();
        }

        private void Theme_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitializing)
            {
                SaveSettingsFromUI();

                // Apply theme immediately to MainWindow root content
                if (App.MainWindow != null && App.MainWindow.Content is FrameworkElement rootElement)
                {
                    rootElement.RequestedTheme = ThemeComboBox.SelectedIndex switch
                    {
                        1 => ElementTheme.Light,
                        2 => ElementTheme.Dark,
                        _ => ElementTheme.Default
                    };
                }
            }
        }
    }
}
