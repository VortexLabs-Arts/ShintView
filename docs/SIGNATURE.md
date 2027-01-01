# Signer ShintView avec SignPath Foundation

**Aujourd'hui, ShintView n'est pas signée.** Ne jamais écrire le contraire avant qu'un installateur signé soit vérifié.

SignPath Foundation signe gratuitement des logiciels libres. Le nom affiché par Windows serait alors « SignPath Foundation », pas « VortexLabs-Arts ».
Conditions lues le 29 décembre 2026 : [signpath.org/terms](https://signpath.org/terms). Demande : [signpath.org/apply](https://signpath.org/apply).

Une signature dit qui a fabriqué le fichier et qu'il n'a pas changé. Elle réduit les alertes, mais ne garantit pas leur disparition : Windows tient aussi compte de la réputation du fichier.

## Ce qui est prêt

- Licence libre (MIT), dépôt public, aucune partie fermée. Les fichiers de Microsoft et d'Avalonia gardent leur propre signature.
- Fabrication entièrement automatique sur GitHub.
- Nom, version, éditeur et droits d'auteur identiques dans tous les fichiers de ShintView.
- Désinstallation fournie, rien n'est changé dans Windows sans accord.
- `.github/workflows/signature.yml` et `.signpath/artifact-configuration.xml`, éteints tant que SignPath n'a pas dit oui.

## Ce qui manque

1. **Une version déjà publiée.** SignPath demande un logiciel déjà sorti sous la forme à signer. Tant que la [page des versions](https://github.com/VortexLabs-Arts/ShintView/releases) est vide, la demande attend.
2. **Une réputation.** Le formulaire demande des preuves que le projet est connu : articles, téléchargements, discussions. C'est le point le plus difficile pour un projet neuf. SignPath peut refuser.
3. **La double authentification** sur GitHub et sur SignPath pour chaque personne qui a accès au projet.
4. **La page « Code signing policy »** ci-dessous, à ajouter au README seulement après l'accord.
5. À demander à SignPath : le programme d'installation vient de Velopack, un autre projet libre. Ont-ils besoin d'une règle spéciale pour le signer ?

## Après un accord

1. Sur SignPath : créer le projet `ShintView`, la règle `release-signing`, y relier « GitHub.com » et coller `.signpath/artifact-configuration.xml`.
2. Sur GitHub, dans les réglages du dépôt : ajouter la variable `SIGNPATH_ORGANIZATION_ID` et le secret `SIGNPATH_API_TOKEN`.
3. Ajouter au README, à la place du texte sur l'alerte :

   > **Code signing policy.** Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).
   > Committers, reviewers and approvers: the owners of [VortexLabs-Arts](https://github.com/VortexLabs-Arts).
   > This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

4. Lancer « Signature » à la main, puis accepter les trois demandes chez SignPath.
