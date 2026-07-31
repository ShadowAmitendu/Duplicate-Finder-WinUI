using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using DupeGuruWinUI.ViewModels;

namespace DupeGuruWinUI.Views
{
    public class ResultsRowTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? GroupHeaderTemplate { get; set; }
        public DataTemplate? FileRowTemplate { get; set; }

        protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
        {
            if (item is GroupHeaderRowViewModel)
            {
                return GroupHeaderTemplate;
            }
            if (item is FileRowViewModel)
            {
                return FileRowTemplate;
            }
            return base.SelectTemplateCore(item, container);
        }

        protected override DataTemplate? SelectTemplateCore(object item)
        {
            if (item is GroupHeaderRowViewModel)
            {
                return GroupHeaderTemplate;
            }
            if (item is FileRowViewModel)
            {
                return FileRowTemplate;
            }
            return base.SelectTemplateCore(item);
        }
    }
}
