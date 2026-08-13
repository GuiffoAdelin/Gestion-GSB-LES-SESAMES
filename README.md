# Gestion GSB LES SÉSAMES

Logiciel de gestion de la scolarité du Groupe Scolaire Bilingue Les Sésames
(Ngaoundéré, Adamaoua, Cameroun).

## Stack

- .NET 8
- Avalonia UI 11.3.10 (MVVM, CommunityToolkit.Mvvm)
- PostgreSQL 16 via Entity Framework Core 8
- QuestPDF pour les reçus
- ClosedXML pour les exports Excel

## Fonctionnalités

- Authentification locale (PBKDF2), rôles Administrateur / Caissier / Consultation
- Élèves, inscriptions, années scolaires
- Grilles tarifaires versionnées (un tarif utilisé par un paiement n'est jamais modifié)
- Encaissement des paiements et génération des reçus PDF au format A5
- Recherche et réimpression des reçus
- Exports Excel multi-feuilles par année scolaire
- Journal d'audit des opérations sensibles

## Configuration de la base

L'application lit `ConnectionStrings:DefaultConnection` dans deux fichiers, chargés
dans cet ordre par `Data/AppDbContextFactory.cs` :

1. `appsettings.json` : gabarit versionné, sans mot de passe réel
2. `appsettings.Local.json` : surcharge locale, **jamais versionnée**

Après avoir cloné le dépôt, créez votre fichier local :

```bash
cp appsettings.json appsettings.Local.json
```

puis remplacez `CHANGEME` par le mot de passe du compte PostgreSQL.

## Base de données

```bash
dotnet ef database update
```

Le compte PostgreSQL doit être propriétaire de la base ou disposer des droits
`CREATE` sur le schéma `public`.

## Compilation

```bash
dotnet build --no-incremental
dotnet run
```

Au premier démarrage, si aucun compte n'existe, l'écran de connexion propose
de créer le compte administrateur de l'établissement.

## Ressources

Déposez le logo officiel dans `Images/logo-ecole.png`. Il est repris dans
l'en-tête des reçus et sur l'écran de connexion.
