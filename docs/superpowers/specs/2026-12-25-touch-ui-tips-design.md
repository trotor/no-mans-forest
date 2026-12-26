# Kosketuskäyttöliittymä, aloitussivu ja tipit (iPhone, iPad, Mac)

Käyttäjä 25.12.2026:
- Peli App Storeen iPad-pelaajille, jotka eivät voi asentaa sitä muuten, "eli ihan casual pelaajat". Close Combat
  -tyyppinen peli.
- "Tee tähän oikea starttisivu"; käyttöliittymä ja pelattavuus uusiksi niin, että käyttöönotto on helppo.
- Kokeiluversiosta iPhonessa: "ei toimi nappien koko. Ne ovat liian pieniä".
- "Tee peliin uusi ui puhelinta ja ipadia varten. Maksu tippisysteemillä ja keksitää lisäarvoa."

Käyttäjän valinta: ohjaustapa A (käskyt kohteen vieressä), tipit alla kuvatulla tavalla ja vaiheiden järjestys §2.
Kohdat, jotka on merkitty **(oma valinta)**, ovat suunnittelijan ehdotuksia: niistä ei ole erikseen puhuttu.

## 1. Tavoite

Pelaaja, joka ei ole ennen pelannut taktiikkapeliä, avaa pelin puhelimessa, antaa ensimmäisen käskyn alle minuutissa
eikä tarvitse ohjetta näppäimistä.

**Ei tehdä:** moninpeliä, palvelinta, mainoksia, Android-versiota tai pystyasentoa.

**Epäonnistumista olisi:**
- Kosketuspeli noudattaa eri sääntöjä kuin hiiripeli.
- Mac-version ohjaus huononee.
- Tippiä pyydetään kesken pelin, tai sillä saa etua taistelussa.

## 2. Vaiheet

| Vaihe | Sisältö | Suunnitelma |
|---|---|---|
| 1 | iOS-pohja, kosketusohjaus, aloitussivu. TestFlightiin kokeiltavaksi | tämä asiakirja, §4–§8 |
| 2 | Ohjattu ensimmäinen taistelu, puuttuvat äänet | suunta §9, oma spec |
| 3 | Päivän taistelu, kaverihaaste | `2026-12-26-daily-battle-design.md` |
| 4 | Tipit, tekijätiedot, kauppatiedot, Mac App Store | suunta §11, oma spec |
| Myöhemmin | Taistelun uusinta, omat kartat | – |

## 3. Vaihtoehdot

| | Hyvää | Huonoa |
|---|---|---|
| **A: käskyt kohteen viereen** (valittu) | Kartta pysyy vapaana. Näkyvissä on vain se, mitä kohteelle voi tehdä. | Napit peittävät hetken kohteen ympäristöä. |
| B: käskypalkki alareunassa | Napit aina samassa paikassa. | Vie puhelimen ruudusta pysyvästi noin kuudesosan. |
| Nykyisen käyttöliittymän suurennus | Pieni työ. | 150 % antaa puhelimessa noin 26 pisteen napit, kun tarvitaan vähintään 44, ja paneelit peittävät kartan. |

Kosketusnäkymä on oma luokkansa nykyisen `Hud`in rinnalla, ei siihen lisättyjä ehtoja **(oma valinta)**: asettelut
ovat niin erilaiset, että yhteinen luokka hidastaisi molempia. Molemmat saavat tekstinsä ja päätöksensä `Nmf.Client`istä.

## 4. Mitat ja asettelu

**Milloin:** kosketusnäkymä on käytössä puhelimessa ja iPadissa aina, ja Macissa käynnistysvalinnalla `--touch` (hiiri
on silloin sormi). iPadin näppäimistön pikanäppäimet toimivat edelleen.

**Yksikkö on piste (pt).** Kosketusnäkymässä yksi käyttöliittymän yksikkö on yksi iOS-piste laitteesta riippumatta.
Asetus "Käyttöliittymän koko" ei näy siellä.

**Säännöt:**
- Jokainen nappi on vähintään 48 pt korkea ja 48 pt leveä, ja nappien väli vähintään 8 pt.
- Teksti on vähintään 13 pt, napeissa 16 pt.
- Kaikki pysyy turva-alueella (lovi, kotipalkki). Kartta täyttää koko ruudun.
- Vain vaaka-asento, molemmin päin.

**Taistelunäkymä:**

```
[ II ][ x1 ]        Ota partion johtajan käskyt        [Kartta][ = ]


        o  o                  [Etene ][Hiivi]
           o  o - - - - - - - - - (+)        [Lisää]
                              [Juokse][Tulta]


[Iskuryhmä][Tukiryhmä][Kaikki]            [Seis][Tuli: vapaa]
```

- **Ylhäällä vasemmalla:** tauko ja nopeus. Nopeus kiertää ×1, ×2, ×4 **(oma valinta: ×8 jää pois)**.
- **Ylhäällä keskellä:** seuraava tavoite. Napautus avaa tehtävän käskyn. Ilmoitukset tulevat sen alle.
- **Ylhäällä oikealla:** kartta ja valikko. Valikossa: jatka, tallenna ja lopeta, käsky, asetukset, aloita alusta.
- **Alhaalla vasemmalla:** ryhmäkortit ja "Kaikki" **(oma valinta)**. Kortissa on nimi ja jokaisesta miehestä palkki:
  vihreä kunnossa, keltainen haavoittunut, tyhjä kehys poissa pelistä. Tila näkyy siis myös ilman väriä.
- **Alhaalla oikealla (oma valinta):** "Seis" pysäyttää valitut miehet, ja tulilupa vaihtaa samoja vaihtoehtoja kuin
  P-näppäin. Ilman niitä ryhmää ei voisi pysäyttää eikä hiipiä ampumatta.
- **Miesten seuraaminen (L)** on kytkin ryhmäpaneelissa.
- **Pois näkymästä:** näppäinvihjeet, havaintojen ja tappioiden laskurit, kello ja kranaattien määrä. Laskurit ja kello
  ovat valikossa. Kranaatinheittimen ammukset näkyvät sen käskynapissa.

Asettelun laskee `TouchLayout` (Nmf.Client): ruudun koko ja turva-alue sisään, nappien suorakulmiot ulos. iPadissa
napit ovat 56 pt, muuten asettelu on sama.

## 5. Eleet

| Ele | Vaikutus |
|---|---|
| Napautus omaan mieheen | valitsee hänen ryhmänsä **(oma valinta: yksi mies valitaan ryhmäpaneelista)**. Jos hänelle voi tehdä jotain (§6), valinta ei muutu, vaan napit avautuvat |
| Napautus ryhmäkorttiin | valitsee ryhmän; valitun ryhmän kortti keskittää kartan siihen |
| Kortin pitkä painallus | ryhmäpaneeli: miehet, kunto, aseet, yhden miehen valinta, asento |
| Napautus maastoon tai kohteeseen | merkki ja käskynapit (§6) |
| Toinen napautus merkkiin | oletuskäsky, eli lista §6:n ensimmäinen nappi |
| Napautus muualle, kun napit ovat auki | sulkee napit antamatta käskyä |
| Vihollisen pitkä painallus | tiedot hänestä (samat kuin hiiren vihjeessä) |
| Yhden sormen veto | liikuttaa karttaa ja lopettaa miesten seuraamisen |
| Kahden sormen nipistys | zoomaa sormien keskikohtaan; sama ele myös liikuttaa |

- Valinta toimii kuten hiirellä: tyhjä valinta tarkoittaa koko joukkuetta. Kosketusnäkymässä se näkyy niin, että
  "Kaikki" on korostettuna. Jokin kortti on siis aina korostettu.
- Tehtävän alussa ensimmäinen ryhmä on valmiiksi valittuna **(oma valinta)**. Jos valittu ryhmä menettää kaikki
  miehensä, valinta siirtyy "Kaikki"-korttiin ja siitä ilmoitetaan. Kun ryhmiä on jäljellä yksi, "Kaikki" jää pois.
- Napautus on alle 10 pt:n liike. Pitkä painallus on 0,5 s.
- Osuma on lähin kohde enintään 22 pt:n päässä sormesta, zoomista riippumatta.
- Kun toinen sormi koskettaa, alkanut napautus peruuntuu. Nipistyksestä ei synny käskyä, vaikka sormet nousisivat
  eri aikaan.
- Eleen päättelee `TouchGesture` (Nmf.Client), joka vastaa hiiren `LeftDrag`ia. Kartta lukee kosketustapahtumat, ja
  Godotin niistä tekemät hiiritapahtumat ohitetaan kartalla. Napit käyttävät niitä edelleen.

## 6. Käskynapit

> 26.12.2026: napautus ei enää avaa näitä nappeja, vaan ne tulevat pitkällä painalluksella. Ks. `2026-12-26-touch-modes-design.md`.

`TouchMenu.Items(session, point, radius)` (Nmf.Client) tekee napit samoista riveistä kuin hiiren valikko
(`ContextMenu.Items`). Uusia sääntöjä ei synny: kosketusnappi antaa täsmälleen saman käskyn kuin valikon rivi.

| Kohde | Napit (ensimmäinen on oletus) | Lisää |
|---|---|---|
| Maasto | Etene · Hiivi · Juokse · Tulta | Ryömi, Hyökkää eteenpäin, Ota asema, Kranaatinheitin, Katkaise johto |
| Vihollinen | Ammu · Hyökkää · Aluetuli · Rynnäkkö | Hyökkää heti (paras tapa), taktiikat nimeltä |
| "?" tai viimeksi nähty | Aluetuli · Hyökkää | Hyökkää heti (paras tapa), taktiikat nimeltä |
| Maassa makaava haavoittunut | Kanna · Etene | muut maaston käskyt |
| Kaatunut | Tutki · Etene · Hiivi · Juokse | muut maaston käskyt |
| Oma mies, jolle voi tehdä jotain | Valitse ryhmä · Sido haava · Laske maahan · Auta kantamaan | – |

- Nappi, jonka käskyä ei voi antaa, jätetään pois. Kaikki rivit ovat aina saatavilla joko nappina tai Lisää-listassa.
- **Lisää** avaa samaan kohtaan listan, jonka rivit ovat 48 pt. Ylimpänä on kytkin "Jonoon": kun se on päällä,
  seuraavat käskyt lisätään jonoon, kunnes kytkin suljetaan. Sillä aikaa näkyvät vain käskyt, joilla on valikossa
  jonorivi, ja "Hyökkää" tarkoittaa parasta tapaa.
- **Aika pysähtyy, kun napit ovat auki (oma valinta).** Asetus "Pysäytä käskyn ajaksi" on oletuksena päällä. Tauko
  kulkee `OverlayPause`n kautta kuten hyökkäyssuunnitelmassa.
- Napit sijoitetaan kohteen ympärille niin, etteivät ne mene ruudun yli, ryhmäkorttien tai yläpalkin päälle.
  Reunassa ne siirtyvät kohteen vapaalle puolelle. Merkki jää aina näkyviin.
- **Hyökkää** avaa hyökkäyssuunnitelman. Siinä on napit Aloita, Vaihda tapa ja Peru. Reitin ja asemien kahvoja vedetään
  sormella, ja reittipisteen pitkä painallus poistaa sen. Jos asetus "Näytä hyökkäyssuunnitelma" on pois päältä, "Hyökkää" hyökkää
  heti parhaalla tavalla. Lisää-listan taktiikat hyökkäävät aina heti, kuten hiiren valikossa.

## 7. Aloitussivu

Sama sivu kaikilla laitteilla, myös Macissa. Tausta on ikonin maailma: sotilas, matala aurinko ja kuusimetsä. Kuvat
tuottaa `tools/art` kahtena kerroksena (tausta ja sotilas), jotta sekä leveä että lähes neliömäinen ruutu täyttyvät.

| Nappi | Milloin | Vaikutus |
|---|---|---|
| **Jatka** (korostettu) | kun tehtävä on jäänyt kesken (§8) | jatkaa sitä; alla tehtävän nimi ja aika |
| **Pelaa** (korostettu) | kun mikään ei ole kesken | ensimmäinen yksittäistehtävä, jota ei ole vielä voitettu; kun kaikki on voitettu, kampanja. Vaiheesta 2 alkaen ensin ohjattu taistelu |
| Päivän taistelu | vaiheesta 3 | §10 |
| Kampanja ja tehtävät | aina | nykyinen lista omalla sivullaan |
| Asetukset | aina | |
| Tue peliä | vaiheesta 4 | §11 |
| Lopeta | vain Macissa, Windowsissa ja Linuxissa | |

- Keskeneräisiä toimintoja ei näytetä harmaina: nappi ilmestyy vasta, kun sen vaihe on valmis.
- Kieli tulee järjestelmästä ja vaihtuu asetuksissa.
- Tehtävälista, kampanja, käsky, asetukset ja loppuraportti tehdään kerran ja ovat samat kaikilla laitteilla: vähintään
  48 yksikön napit, ja listat rullaavat sormella. Macissa niihin vaikuttaa edelleen asetus "Käyttöliittymän koko".
  Vain taistelunäkymiä on kaksi.
- Tallennukseen lisätään pelin ja sisällön tunniste, jotta vanhentunut tallennus tunnistetaan ilman koko tehtävän
  uudelleenajoa. Jos tallennus on vanhasta versiosta, Jatka-napin tilalla on "Aloita *tehtävä* alusta" ja syy lyhyesti.

## 8. iOS-pohja

Kokeiluversio osoitti nämä tarpeellisiksi. Ne viedään repoon testeineen:

- **Käännös laitteelle (NativeAOT):** YAML-kokoelmille annetaan rakentajat nimeltä, ja JSON (tallennus, kampanja,
  edistyminen, asetukset) käyttää käännösaikaista koodia. Pelin kirjastot ja YamlDotNet jätetään karsimatta.
- **Tarkistus:** Macissa ajettava pieni NativeAOT-ohjelma lataa kaiken `content/`-sisällön ja jatkaa tallennuksen samaan
  tilaan (`StateHash`) kuin tavallinen .NET. Koontiskripti ajaa sen ennen jokaista iOS-koontia, koska viat näkyvät
  vain ajossa.
- **Koonti:** `tools/iphone.sh` Rallipelin mallin mukaan: vienti, arkisto, `content/` paketin sisään, allekirjoitus.
  Lataus TestFlightiin vain valinnalla. Avaimet luetaan repon ulkopuolelta.
- **Automaattinen tallennus:** kun peli siirtyy puhelimessa tai iPadissa taustalle, se pysähtyy ja tallentaa omaan
  paikkaansa. Näin tehtävä jatkuu, vaikka iOS sulkisi pelin, eikä pelaajan itse tekemä tallennus katoa.
  - Automaattinen tallennus poistuu, kun tehtävä päättyy, aloitetaan alusta tai vaihtuu toiseen.
  - Jatka-nappi avaa automaattisen tallennuksen, tai jos sitä ei ole, pelaajan oman. Kun tehtävä on voitettu tallennuksen
    jälkeen, oma tallennus näkyy enää tehtävälistassa. Kampanjan tallennuksen säännöt pysyvät ennallaan.
  - Macissa tallennus toimii kuten nyt.
- **Jatkamisen kesto:** lataus ajaa tehtävän alusta, joten se mitataan iPhonessa. Tavoite on enintään 10 s puolen tunnin
  pelistä, ja latauksen edistyminen näkyy. Jos tavoite ei täyty, siitä tehdään oma työ ennen vaihetta 4.
- **Laitteet:** iPhone ja iPad, iOS 16 tai uudempi, tunnus `fi.inetor.nomansforest`.

**Vaihe 1 on valmis, kun**
1. `TouchLayout`-testit menevät läpi ruuduilla 667 × 375, 844 × 390, 956 × 440, 1180 × 820 ja 1376 × 1032: mitat
   §4:n mukaiset, mikään ei mene päällekkäin eikä turva-alueen yli.
2. `TouchGesture`- ja `TouchMenu`-testit kattavat §5:n ja §6:n taulukot. Jokaisesta kohteesta kosketusnapin käsky on sama
   kuin `ContextMenu`n rivin.
3. Nykyiset testit menevät läpi, ja Macin hiiriohjaus toimii kuten ennen.
4. Iskuosaston voi pelata iPhonessa alusta loppuun ilman näppäimistöä. Tulitaistelussa nopeus on vähintään 45 kuvaa
   sekunnissa, muuten 60.
5. Tehtävä jatkuu, kun peli on suljettu kokonaan kesken taistelun.

iPadia ei ole testattavana. Asettelu tarkistetaan Macissa iPadin mitoilla, ja oikealla laitteella se pitää kokeilla
ennen julkaisua, esimerkiksi TestFlight-testaajan avulla.

## 9. Vaihe 2: ohjattu ensimmäinen taistelu ja äänet

- Noin viiden minuutin taistelu Karhumäen kartalla. Peli neuvoo yhden asian kerrallaan siinä kohdassa, jossa sitä
  tarvitaan: valitse ryhmä, etene, hiivi, tulta, hyökkää. Seuraava neuvo tulee, kun pelaaja on tehnyt edellisen.
  Ei pitkää käskytekstiä. Ohjauksen voi ohittaa ja pelata uudestaan.
- 20 äänellä ei ole vielä tiedostoa: osumat, lataukset, askeleet, ryömintä, kranaatin heitto, kaatuminen, lähitaistelu,
  tutkiminen ja käyttöliittymä. Ne haetaan `tools/audio`n kautta vapailla lisensseillä, ja lisäksi metsän taustaääni.
- Puheen ja musiikin säätimet piilotetaan, kunnes niille on sisältöä.

## 10. Vaihe 3: päivän taistelu ja kaverihaaste

- **Päivän taistelu:** tehtävä ja siemen lasketaan päivämäärästä, joten kaikilla samaa versiota pelaavilla on sama
  tilanne ilman palvelinta. Päivä vaihtuu pelaajan omana keskiyönä. Ensimmäinen yritys on päivän tulos, ja harjoitella
  saa sen jälkeen vapaasti. Tuloksen voi kopioida tekstinä.
- **Haasta kaveri:** koodi sisältää tehtävän, siemenen ja version. Uudet siemenet rajataan niin pieniksi, että koodi on
  noin kymmenen merkkiä. Jos kaverin versio on eri, peli kertoo, että taistelu voi poiketa.
- Tehtäviä on nyt kaksi, joten vaihtelu tulee siemenestä. Uudet tehtävät ja yllätykset (roadmapin Työlista) lisäävät
  päivän taistelun arvoa eniten.

## 11. Vaihe 4: tipit ja kauppa

- **Koko peli on ilmainen:** ei mainoksia, lukittuja tehtäviä tai etua maksamalla.
- **Kolme tippiä**, noin 2, 5 ja 10 €. Hinta näytetään aina kaupan antamana.
- Tipit ovat **kertaostoja (oma valinta)**, eli saman tipin voi antaa kerran. Silloin kiitos palautuu varmasti uudelle
  laitteelle "Palauta ostot" -napista. Toistettavat ostot eivät palaudu yhtä luotettavasti.
- **Kiitos mistä tahansa tipistä:** omien sotilaiden nimet ja kasvot sekä tukijan merkki aloitussivulla. Nimi on vain
  näyttönimi: kampanja, tallennus ja `StateHash` käyttävät alkuperäistä. Kasvoja on nyt kahdeksan.
- **Pyyntö:** yksi maininta ensimmäisen voitetun tehtävän loppuraportissa. Sen jälkeen vain "Tue peliä" -sivu.
- Ostokoodi tehdään Rallipelin `Kauppa.swift`- ja `Kauppa.cs`-tiedostojen mallista.
- **Ennen julkaisua:** tekijätiedot peliin (OpenStreetMap, Copernicus/ESA, äänet, fontit), tietosuojasivu, totuudenmukainen
  ikäraja sotapelille ja Mac App Store -paketti. Kauppateksteissä ei käytetä Close Combat -nimeä.
- Tipit tuottavat yleensä vähemmän kuin maksullinen versio, joten tulot voivat jäädä pieniksi. Käyttäjä tietää tämän.

## 12. Rakentajan päätettävissä

Luokkajako `Nmf.Game`n sisällä, animaatiot, värien tarkat arvot, kartan aloituszoom puhelimessa (mies vähintään noin
16 pt) ja iPadin ikkunointi (koko ruutu, jos iPadOS sen sallii). `GameRoot` on jo lähes 1 900 riviä: kosketussyöte ja
kosketusnäkymä tulevat omiin tiedostoihinsa. README päivitetään englanniksi ja suomeksi.
