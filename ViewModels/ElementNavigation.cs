using CommunityToolkit.Mvvm.ComponentModel;

namespace Gestion_GSB_LES_SESAMES.ViewModels;

public partial class ElementNavigation : ObservableObject
{
    [ObservableProperty]
    private bool _estActif;

    public ElementNavigation(string nom)
    {
        Nom = nom;
    }

    public string Nom { get; }
}
