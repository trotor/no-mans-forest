# Pidempi kampanja ja oma-aloitteiset miehet (26.12.2026)

Käyttäjä: "Paranna kampanjoita ja automatiikkA". Tarkennus kysyttiin: miehet toimivat itse, ja kampanjaan lisää tehtäviä.

## 1. Kampanja: viisi lukua, joka luvussa eri asia

| Luku | Tehtävä | Mitä opitaan |
| --- | --- | --- |
| 1 | Ensimmäinen taistelu (heinäkuu 1942) | ohjattu alku |
| 2 | Iskuosasto (heinäkuu 1942) | hyökkäys kumpareelle ja paluu |
| 3 | **Vastaisku** (syyskuu 1942), uusi | sama kumpare pidetään, kunnes reservi ehtii |
| 4 | **Latu** (joulukuu 1942), uusi | väijytys: kuriirin laukku ennen kuin hän ehtii perille |
| 5 | Hylky (tammikuu 1943) | haku ja pelastus |

- Uusi tavoite `hold`: alue ja aika. Täyttyy, kun aika on kulunut tai kaikki viholliset ovat poissa taistelusta. Asema on menetetty, kun
  vihollinen on alueella eikä yhtään omaa ole. Jäljellä oleva aika näkyy tavoitteen perässä.
- Tapahtuman ehto `zone` voi koskea yhtä ryhmää (`squad`): Ladussa vain kuriirin perillepääsy hävittää tehtävän.
- `pick_up`-tavoitteella voi olla `area`: alue, johon opas näyttää, kunnes esineen kantaja on nähty.
- Kesken oleva kampanja jatkuu oikeasta kohdasta: seuraava luku on viimeksi voitetun tehtävän jälkeinen. Joukkueeseen myöhemmin lisätyt
  miehet liittyvät myös kesken olevaan kampanjaan.

## 2. Miehet toimivat itse

Koskee vain pelaajan miehiä tehtävissä (`Unit.OwnInitiative`). Pelaajan käsky voittaa aina.

- **Etenemisen jatkaminen:** tulen keskeyttämä liike jatkuu omaan tahtiin, kun mies on ollut 8 s rauhassa eikä näkyvää vihollista ole 60 metrin
  sisällä. Kortissa lukee "Jatkaa kohta". Seis, asento, tulikäsky tai uusi käsky peruu jatkamisen.
- **Lääkintämies** lähtee itse enintään 60 metrin päähän, kun haavoittunutta ei ammuta eikä hänen lähellään näy vihollista. Tulen alla
  pysyy vanha 20 metrin raja.
- **Suojatuli:** joutilas pikakivääriampuja ampuu paikkaan, josta vihollinen juuri ampui, kun oma mies etenee sen lähellä. Ei, jos etenijöiden
  on käsketty hiipiä, tuli ei ole vapaa, oma mies on linjalla tai lippaita on alle kolme. Viisi sekuntia kerrallaan.

## 3. Mittaus

`nmf probe-mission --mission <id> --go x,y` pelaa minkä tahansa tehtävän yksinkertaisilla käskyillä: miehet paikkaan, esine kaatuneelta, paluu.
`--mortar` lisää pelaajan, joka tilaa kranaatinheittimen tulen sinne, mistä vihollisen kerrotaan tulevan.

Vastaisku voitettiin aluksi aina ilman yhtään käskyä. Kranaatit, moraali tai yhtäaikaiset aallot eivät muuttaneet sitä: potero on niin hyvä
suoja, että ratkaisi miesmäärä. Nyt vihollisia on 24–27, ja kokoontumisesta kerrotaan 90 s ennen hyökkäystä, jolloin tuli ehtii perille.
Ilman käskyjä voitto 19/24 ja tappiot 4,0/8, kranaatinheittimen kanssa 21/24 ja 3,5/8.
