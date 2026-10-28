using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Sincroniza.Installer.App.Views
{
    public partial class ManageView : UserControl
    {
        public ManageView()
        {
            InitializeComponent();
        }

        // The options slide in when the section opens, so they read as coming from the header.
        private void OnBodyVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (Body.IsVisible)
            {
                ((Storyboard)FindResource("ScreenEnter")).Begin(Body);
            }
        }
    }
}
