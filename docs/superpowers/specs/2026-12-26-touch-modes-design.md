# Kosketus: tapa ensin, sitten napautus (26.12.2026)

Käyttäjä kokeiltuaan: "Käyttöliittymä on hankala käyttää. Helpompo olisi erilliken moodi ja sit vain klikkaa kartaöa".

## 1. Mikä oli hankalaa

Jokainen napautus avasi neljä nappia ja pysäytti ajan, eli käsky vaati kaksi osumaa ja katseen siirtämisen. Nopea tapa
(kaksoisnapautus) oli piilossa, ja sen merkitys vaihtui sen mukaan, mitä viimeksi oli tehty.

## 2. Tavat

- Oikeassa reunassa on allekkain viisi nappia: **Etene, Hiivi, Juokse, Ammu, Hyökkää**. Valittu on messinkiä ja pysyy, kunnes
  pelaaja valitsee toisen. Tehtävä alkaa aina tavalla Etene.
- **Yksi napautus on yksi käsky**, heti ja ilman taukoa. Kohdan yllä lukee hetken, mikä käsky annettiin.

| Kohde | Etene, Hiivi, Juokse | Ammu | Hyökkää |
|---|---|---|---|
| Maasto | liiku sillä tavalla | aluetuli | hyökkää eteenpäin |
| Vihollinen | ammu häntä | ammu häntä | hyökkäyssuunnitelma (tai heti, jos se on asetuksissa pois) |
| "?" tai viimeksi nähty | aluetuli | aluetuli | hyökkäyssuunnitelma |
| Kaatunut, haavoittunut | tutki, kanna | tutki, kanna | tutki, kanna |
| Oma mies | valitse ryhmä | valitse ryhmä | valitse ryhmä |

- Vihollisen luo ei kävellä vahingossa: liikkumistavoilla napautus viholliseen on tulta.
- Säännöt ovat `TouchModes.Order`issa. Se valitsee yhden käskyn samoista riveistä kuin hiiren valikko, joten uusia käskyjä ei synny.

## 3. Loput käskyt

Pitkä painallus kartalla avaa kohdan kaikki käskyt (aiempi `TouchMenu` ja *Lisää*: ryömi, asema, kranaatinheitin, taktiikat, jono).
Vihollisesta näkyy samalla ylhäällä, mitä miehet hänestä tietävät. Asetus "Pysäytä peli, kun käskylista on auki" koskee tätä listaa.

Kaksoisnapautus, odotus sen varalta ja muistettu liikkumistapa (`TapPair`, `WayToMove`) on poistettu.

## 4. Asettelu

Napit ovat 84 pt leveitä ja vähintään 48 pt korkeita myös pienimmässä puhelimessa (`TouchLayout.Battle`, `Modes`). Vihjeet ja kyltit pysyvät
niiden vasemmalla puolella. Hyökkäyssuunnitelman ajaksi napit väistyvät.
