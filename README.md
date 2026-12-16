# E-Campus

## Prérequis
- .NET 10 SDK, Node.js, MySQL

## Backend

cd backend
dotnet restore

# Secrets (à remplacer par vos valeurs)
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=ecampus;User=root;Password=VOTRE_MDP;"
dotnet user-secrets set "Jwt:Key" "UNE_CLE_ALEATOIRE_DE_PLUS_DE_32_CARACTERES"
dotnet user-secrets set "SeedAdmin:Password" "MOT_DE_PASSE_ADMIN"
dotnet user-secrets set "Email:Password" "CODE_SMTP"

# Adapter Email:Username et Email:FromAddress dans appsettings.json

dotnet run

Les migrations sont appliquées automatiquement au démarrage.
L'admin est créé avec l'email de SeedAdmin:Email.

## Frontend

cd frontend
npm install
# Créer .env.local avec : API_URL=
npm run dev

pour générer Tailwind proprement

Arrêtez le terminal Tailwind (Ctrl+C), puis relancez-le dans D:\Project\e-campus\frontend :
npx @tailwindcss/cli -i ./Styles/app.css -o ./wwwroot/css/tailwind.css --watch

## Architecture des services (ports)

| Service | Port local | Rôle |
|---|---|---|
| Frontend Blazor | **3000** | Interface web |
| Backend API | **5232** | Authentification, utilisateurs, classes, e-Babillard, e-TextBook |
| MySQL | **3306** (local) / **3307** (Docker) | Base principale `ecampus` |
| Mailpit | **8025** | Boîte mail de test |

> Le module **e-TextBook** n'est plus un service séparé (l'ancien port 5141 n'est plus utilisé).
> Ses routes sont servies par le backend principal sur le port **5232** et ses tables
> `Seances` / `Commentaires` vivent dans la base `ecampus`.

## e-TextBook (intégré au backend 5232)

Toutes les routes sont protégées par le JWT du backend :
`Authorization: Bearer <token>`. Préfixe : `/api/seances`.

| Méthode | Route | Rôles autorisés |
|---|---|---|
| GET | `/api/seances` | Tous les authentifiés (étudiant/parent filtrés sur leurs classes) |
| GET | `/api/seances/{id}` | Tous les authentifiés |
| POST | `/api/seances` | Admin, ResponsableAcademique, Enseignant |
| PUT | `/api/seances/{id}` | Admin, ResponsableAcademique, Enseignant |
| DELETE | `/api/seances/{id}` | Admin, ResponsableAcademique |
| POST | `/api/seances/{id}/commentaires` | Tous les authentifiés (auteur = utilisateur du token) |
| PUT | `/api/seances/{id}/cloturer` | Admin, ResponsableAcademique, Enseignant |
| PUT | `/api/seances/{id}/valider` | Admin, ResponsableAcademique |
| PUT | `/api/seances/{id}/rejeter` | Admin, ResponsableAcademique |
| PUT | `/api/seances/{id}/reporter` | Admin, ResponsableAcademique |
| PUT | `/api/seances/{id}/annuler` | Admin, ResponsableAcademique |

Cycle de vie : `Programmee` → `Cloturee` → `Validee` / `Rejetee`, avec `Reportee` et `Annulee`
comme états alternatifs. Un enseignant ne peut modifier que ses propres séances.

Exemple de création (`classeId` et `enseignantId` sont les identifiants **int** de l'application principale) :

```json
{
  "date": "2026-12-10T08:00:00",
  "heureDebut": "08:00:00",
  "heureFin": "10:00:00",
  "contenu": "Cours sur les fonctions dérivées",
  "travailDonne": "Exercices chapitre 3",
  "matiereId": "11111111-1111-1111-1111-111111111111",
  "classeId": 1,
  "enseignantId": 2
}
```

La migration `Add_ETextBook` est appliquée automatiquement au démarrage du backend.