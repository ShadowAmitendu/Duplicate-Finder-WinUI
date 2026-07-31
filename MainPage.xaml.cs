using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.UI;
using Microsoft.UI.Text;
using Windows.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using DupeGuruWinUI.ViewModels;
using DupeGuruWinUI.Core;
using DupeGuruWinUI.Views;

namespace DupeGuruWinUI
{
    public sealed partial class MainPage : Page
    {
        public MainViewModel ViewModel { get; } = new MainViewModel();

        public MainPage()
        {
            this.InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            ViewModel.LoadSettings();
        }

        // Stepper UI helper: visibility by step
        public Visibility GetStepVisibility(int currentStep, int stepIndex)
        {
            return currentStep == stepIndex ? Visibility.Visible : Visibility.Collapsed;
        }

        // Stepper UI helper: step color background
        public Brush GetStepBackground(int currentStep, int stepIndex)
        {
            try
            {
                if (Application.Current != null)
                {
                    if (currentStep == stepIndex)
                    {
                        if (Application.Current.Resources.TryGetValue("SystemControlHighlightAccentBrush", out var accent))
                            return (Brush)accent;
                    }
                    else if (currentStep > stepIndex)
                    {
                        if (Application.Current.Resources.TryGetValue("SystemFillColorSuccessBrush", out var success))
                            return (Brush)success;
                    }
                    else
                    {
                        if (Application.Current.Resources.TryGetValue("SystemControlPageTextBaseMediumBrush", out var textBrush))
                            return (Brush)textBrush;
                    }
                }
            }
            catch { }
            return new SolidColorBrush(currentStep == stepIndex ? ColorHelper.FromArgb(255, 90, 76, 246) : (currentStep > stepIndex ? ColorHelper.FromArgb(255, 46, 125, 50) : ColorHelper.FromArgb(255, 117, 117, 117)));
        }

        // Stepper UI helper: step font weight
        public FontWeight GetStepFontWeight(int currentStep, int stepIndex)
        {
            return currentStep == stepIndex ? FontWeights.Bold : FontWeights.Normal;
        }

        // Helper: description of scan type
        public string GetScanTypeDescription(ScanType type)
        {
            switch (type)
            {
                case ScanType.Contents:
                    return "Compares the actual content (bytes) of files. Finds identical files even if they have different names.";
                case ScanType.Filename:
                    return "Compares only the file names. Very fast, but does not check the file contents.";
                case ScanType.Folders:
                    return "Compares directories to find duplicate folders.";
                default:
                    return string.Empty;
            }
        }

        // Step Navigation handlers
        private void NextToSettings_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.CurrentStep = 1;
        }

        private void BackToFolders_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.CurrentStep = 0;
        }

        private void BackToSetup_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.CurrentStep = 0;
        }

        private async void StartScan_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.TargetFolders.Count == 0)
            {
                var noFolderDialog = new ContentDialog
                {
                    Title = "No target folders",
                    Content = "Please add at least one folder to scan.",
                    CloseButtonText = "OK",
                    XamlRoot = this.XamlRoot
                };
                await noFolderDialog.ShowAsync();
                return;
            }

            var settings = AppSettings.Load();
            var exclusionsList = new List<string>();
            if (!string.IsNullOrWhiteSpace(settings.GlobalExclusions))
            {
                exclusionsList = settings.GlobalExclusions
                    .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
            }

            var engine = new ScanEngine
            {
                Mode = ViewModel.SelectedMode,
                Type = ViewModel.SelectedScanType,
                MinMatchPercentage = ViewModel.MinMatchPercentage,
                MixFileKind = ViewModel.MixFileKind,
                MinSizeThreshold = ViewModel.GetMinSize(),
                MaxSizeThreshold = ViewModel.GetMaxSize(),
                ExcludedFolderNames = exclusionsList
            };

            foreach (var target in ViewModel.TargetFolders)
            {
                engine.Targets.Add((target.Path, target.State));
            }

            // Setup CancellationToken
            var cts = new CancellationTokenSource();
            ViewModel.SetCancellationTokenSource(cts);

            // Initialize Progress UI Properties
            ViewModel.ProgressPhase = "Walking directories...";
            ViewModel.ProgressPercentage = 0;
            ViewModel.ProgressIsIndeterminate = true;
            ViewModel.ProgressDetails = "Starting scanner...";

            // Transition to Step 3: Progress
            ViewModel.CurrentStep = 2;

            var progress = new Progress<ScanProgress>(p =>
            {
                DispatcherQueue.TryEnqueue(() =>
                {
                    ViewModel.ProgressPhase = p.Phase;
                    ViewModel.ProgressPercentage = p.Percentage;
                    ViewModel.ProgressIsIndeterminate = p.Percentage <= 0 || p.Percentage >= 100;

                    if (p.TotalFiles > 0)
                    {
                        ViewModel.ProgressDetails = $"Files: {p.FilesProcessed} / {p.TotalFiles}";
                    }
                    else
                    {
                        ViewModel.ProgressDetails = string.Empty;
                    }
                });
            });

            try
            {
                // Run Scan asynchronously
                var groups = await engine.ScanAsync(progress, cts.Token);

                if (!cts.Token.IsCancellationRequested)
                {
                    if (groups.Count == 0)
                    {
                        ViewModel.CurrentStep = 1; // Back to settings
                        var noDupesDialog = new ContentDialog
                        {
                            Title = "No duplicates found",
                            Content = "Scanning completed. No duplicate files matching the criteria were found.",
                            CloseButtonText = "OK",
                            XamlRoot = this.XamlRoot
                        };
                        await noDupesDialog.ShowAsync();
                    }
                    else
                    {
                        // Initialize Results and transition to Step 4: Results
                        ViewModel.Results.Initialize(groups);
                        ViewModel.CurrentStep = 3;
                    }
                }
                else
                {
                    // Cancelled, go back to settings
                    ViewModel.CurrentStep = 1;
                }
            }
            catch (Exception ex)
            {
                ViewModel.CurrentStep = 1; // Back to settings
                var errorDialog = new ContentDialog
                {
                    Title = "Scan Error",
                    Content = $"An error occurred during the scan: {ex.Message}",
                    CloseButtonText = "OK",
                    XamlRoot = this.XamlRoot
                };
                await errorDialog.ShowAsync();
            }
        }

        private void RevealInExplorer_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is FileRowViewModel fileRow)
            {
                string path = fileRow.File.Path;
                if (File.Exists(path) || Directory.Exists(path))
                {
                    // Reveal file in Explorer
                    Process.Start("explorer.exe", $"/select,\"{path}\"");
                }
            }
        }

        private void ResultsListView_DoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e)
        {
            if (ViewModel.Results.SelectedItem is FileRowViewModel)
            {
                ViewModel.Results.OpenFileCommand.Execute(null);
            }
        }
    }
}

