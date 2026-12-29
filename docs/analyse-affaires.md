# Analyse d'affaires — gestion des demandes de prêt

> **Étude de cas fictive.** L'institution, les personnes et les données sont inventées. Aucun
> utilisateur réel n'a été consulté : les besoins ci-dessous sont des hypothèses de travail qu'il
> faudrait valider en atelier avec les équipes concernées.

## 1. Contexte et besoin

Une institution financière fictive traite ses demandes de prêt aux particuliers (personnel, auto,
rénovation) par courriel et dans des chiffriers. Problèmes supposés :

| Problème | Effet |
|---|---|
| Le statut d'un dossier n'est visible que par la personne qui le traite | Relances, dossiers oubliés |
| Chaque analyste applique les critères à sa façon | Décisions inégales et difficiles à justifier |
| Une même personne peut analyser et approuver | Risque de fraude et de conflit d'intérêts |
| Aucune trace fiable des changements | Vérification interne et plaintes difficiles à traiter |
| Les indicateurs sont compilés à la main | La direction décide avec des chiffres en retard |

**Objectif :** un outil unique où une demande suit un parcours contrôlé, est évaluée selon des règles
transparentes et laisse une trace vérifiable.

### Indicateurs de succès proposés

- Délai médian entre la soumission et la décision.
- Part des décisions qui vont à l'encontre de l'avis du moteur (dérogations), toutes justifiées.
- Zéro dossier décidé par la personne qui l'a analysé.
- Temps de production du rapport mensuel.

Les valeurs de départ sont inconnues (cas fictif) : la première étape d'un vrai projet serait de les
mesurer.

## 2. Parties prenantes

| Partie | Attente principale | Influence |
|---|---|---|
| Demandeur | Déposer une demande et connaître son avancement | Faible |
| Analyste de crédit | File de travail claire, explication du score | Forte |
| Gestionnaire | Approuver, suivre les volumes et les délais | Forte |
| Administrateur | Gérer les accès et la politique de crédit | Moyenne |
| Conformité et vérification interne | Traçabilité, séparation des tâches, protection des renseignements (Loi 25) | Forte |
| TI et sécurité | Exploitation, sauvegardes, coûts | Moyenne |

## 3. Processus cible

```mermaid
stateDiagram-v2
    [*] --> Brouillon
    Brouillon --> Soumise : demandeur soumet
    Brouillon --> Retirée : demandeur
    Soumise --> Retirée : demandeur
    Soumise --> EnAnalyse : analyste prend en charge
    EnAnalyse --> EnApprobation : analyste recommande
    EnApprobation --> Approuvée : gestionnaire
    EnApprobation --> Refusée : gestionnaire
    EnApprobation --> EnAnalyse : gestionnaire retourne
    Approuvée --> [*]
    Refusée --> [*]
    Retirée --> [*]
```

### Règles d'affaires

1. Personne ne traite ni ne décide sa propre demande.
2. La personne qui recommande ne peut pas décider, même si elle a aussi le rôle de gestionnaire.
3. Une règle éliminatoire interdit l'approbation.
4. Une décision contraire à l'avis du moteur ou à la recommandation exige au moins 20 caractères de
   justification.
5. Le score est figé à la soumission avec la version de la politique : changer la politique ne
   réécrit pas le passé.
6. L'administrateur ne lit pas les dossiers de prêt.
7. Le demandeur ne voit ni le score ni les notes internes. À confirmer avec la conformité : une
   personne peut avoir le droit de connaître les renseignements et les principaux facteurs d'une
   décision automatisée ; ici la décision reste humaine.

## 4. Options de solution

| Critère (poids) | A. Chiffrier partagé amélioré | B. Progiciel d'octroi de crédit | C. Application sur mesure |
|---|---|---|---|
| Contrôle du parcours et des rôles (30 %) | 1 | 4 | 5 |
| Traçabilité (20 %) | 1 | 4 | 5 |
| Coût initial (20 %) | 5 | 1 | 2 |
| Délai de mise en place (15 %) | 5 | 3 | 2 |
| Adaptation des règles (15 %) | 3 | 3 | 5 |
| **Total pondéré sur 5** | **2,7** | **3,05** | **3,95** |

Notes de 1 (faible) à 5 (fort), attribuées par jugement pour l'exercice.

**Choix : C**, avec un périmètre limité. Dans la vraie vie, B resterait à évaluer sérieusement : un
progiciel apporte la conformité, les intégrations et le soutien qu'une application maison doit
construire et maintenir. C se justifie ici parce que le projet sert à démontrer la démarche.

### Choix techniques

| Décision | Choix | Raison |
|---|---|---|
| Base de données | PostgreSQL | Gratuit, léger en conteneur, `jsonb` pour l'évaluation figée, déclencheurs pour le journal, offre gérée dans Azure. SQL Server serait aussi valable si l'organisation en a déjà l'expertise. |
| Évaluation | Moteur de règles par tranches, pas de modèle statistique | Explicable ligne par ligne, modifiable sans redéploiement, aucune donnée historique réelle pour entraîner un modèle. |
| API | ASP.NET Core sur .NET 10 (version à soutien long terme) | |
| Interface | Angular | |

## 5. Récits utilisateurs et critères d'acceptation

Priorité selon MoSCoW (M : indispensable, S : important, C : souhaitable).

| # | Récit | Priorité | Critères d'acceptation |
|---|---|---|---|
| R1 | Comme demandeur, je veux enregistrer un brouillon et le soumettre. | M | Les limites par produit sont vérifiées ; les erreurs sont indiquées par champ ; après la soumission, le brouillon n'est plus modifiable. |
| R2 | Comme demandeur, je veux suivre mes demandes. | M | Je ne vois que mes dossiers ; ceux des autres sont introuvables, même avec leur identifiant. |
| R3 | Comme analyste, je veux une file des demandes à traiter. | M | Filtre par statut, recherche, tri par ancienneté, pagination ; les brouillons n'apparaissent pas. |
| R4 | Comme analyste, je veux comprendre le score. | M | Pour chaque règle : valeur, tranche atteinte, points ; les règles éliminatoires sont signalées. |
| R5 | Comme analyste, je veux recommander une décision. | M | Seul l'analyste assigné peut le faire ; un commentaire est obligatoire. |
| R6 | Comme gestionnaire, je veux approuver, refuser ou retourner un dossier. | M | Les règles 1 à 4 s'appliquent ; un écran périmé est refusé. |
| R7 | Comme vérificateur, je veux un journal inaltérable. | M | Chaque changement ajoute une ligne dans la même transaction ; la base refuse toute modification ; l'intégrité est vérifiable à l'écran. |
| R8 | Comme gestionnaire, je veux un tableau de bord. | S | Volumes, taux d'approbation, délai médian, dérogations, décisions par mois. |
| R9 | Comme gestionnaire, je veux exporter vers Excel ou CSV. | S | Fichiers lisibles par Excel en français ; aucune cellule exécutable. |
| R10 | Comme administrateur, je veux modifier la politique de crédit. | S | Nouvelle version à chaque changement ; les anciennes restent. |
| R11 | Comme administrateur, je veux voir l'effet d'un changement avant de le publier. | S | Nombre de dossiers dont l'avis changerait, sans rien enregistrer. |
| R12 | Comme administrateur, je veux gérer les rôles. | S | Impossible de modifier ses propres rôles ou de cumuler administration et traitement. |
| R13 | Comme demandeur, je veux être avisé par courriel. | C | Non réalisé. |
| R14 | Comme demandeur, je veux joindre mes pièces justificatives. | C | Non réalisé. |

## 6. Carnet de produit (Scrum)

Découpage proposé en itérations de deux semaines. Le découpage est un plan : le projet a été réalisé
par une seule personne, sans cérémonies Scrum réelles.

| Itération | But | Récits | Points |
|---|---|---|---|
| 1 | Déposer une demande et la traiter de bout en bout | R1, R2, R5, R6 | 21 |
| 2 | Décisions explicables et traçables | R4, R7 | 13 |
| 3 | Pilotage | R3, R8, R9 | 13 |
| 4 | Gouvernance de la politique | R10, R11, R12 | 13 |
| Ensuite | Avis, pièces jointes, authentification fédérée (Entra ID), réinitialisation de mot de passe | R13, R14 | à estimer |

**Définition de terminé :** code revu, tests automatisés pour le cas permis et le cas refusé,
intégration continue verte, parcours vérifié dans le navigateur, documentation à jour.

## 7. Risques

| Risque | Réponse |
|---|---|
| Les règles par défaut sont inventées | Les faire valider par la gestion du risque avant tout usage réel. |
| Biais dans les critères (l'ancienneté en emploi désavantage certains groupes) | Revue d'équité et suivi des taux d'approbation par segment. |
| Renseignements personnels | Évaluation des facteurs relatifs à la vie privée (Loi 25), conservation limitée, hébergement au Canada. |
| Résistance au changement | Impliquer les analystes dans la définition des tranches ; la dérogation justifiée reste possible. |
