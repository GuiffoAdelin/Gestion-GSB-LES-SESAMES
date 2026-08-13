namespace Gestion_GSB_LES_SESAMES.ViewModels;

public class PlaceholderViewModel : ViewModelBase
{
    public PlaceholderViewModel(string titre, string sousTitre = "Cet écran n'est pas accessible pour le moment.")
    {
        Titre = titre;
        SousTitre = sousTitre;
    }

    public string Titre { get; }
    public string SousTitre { get; }
}
