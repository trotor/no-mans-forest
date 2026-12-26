# Vaihe 3: päivän taistelu ja kaverihaaste (26.12.2026)

Pohjana `2026-12-25-touch-ui-tips-design.md` §10 (hyväksytty suunta). Käyttäjä 26.12.2026: "Sitten seuraavaa tikettiä alle".

## 1. Tavoite

Pelaajalla on joka päivä syy avata peli, ja tuloksen voi lähettää kaverille, joka pääsee samaan taisteluun. Ilman palvelinta,
tunnuksia ja tietojen keräämistä.

## 2. Päivän taistelu

- Tehtävä ja siemen lasketaan pelaajan omasta päivämäärästä (`DailyBattle.On`). Mukana ovat tehtävät, joissa on `variation:`,
  vuorotellen: nyt Hylky ja Iskuosasto. Testikentät ja aina samanlainen Ensimmäinen taistelu eivät ole mukana.
- **Päivän tulos on ensimmäinen loppuun pelattu taistelu**, voitto tai tappio **(oma valinta)**. Kesken jätetty ei ole tulos,
  jottei puhelu tai väärä napautus vie päivää. Sen jälkeen samaa saa harjoitella vapaasti, eikä tulos muutu.
- Taistelu tunnistetaan tehtävästä ja siemenestä, ei erillisestä tilasta. Jatkettu tallennus kirjautuu siis oikein, ja
  keskiyön yli jatkunut taistelu kirjautuu eiliselle.
- Tulokset ovat samassa tiedostossa kuin muu edistyminen (`MissionProgress.Daily`, päivä → tulos).

## 3. Haaste

- Koodi on kymmenen merkkiä, `ABCDE-FGHJK`: tehtävä 10 bittiä (tiiviste tunnuksesta), siemen 20, version tiiviste 10 ja tarkiste 10.
  Merkeissä ei ole kirjaimia I, L, O ja U; I ja L luetaan ykköseksi ja O nollaksi. Pienet kirjaimet käyvät.
- **Uudet siemenet ovat 1 – 1 048 575**, joten minkä tahansa yksittäisen tehtävän voi antaa haasteeksi. Vanhat siemenet
  toimivat, mutta niistä ei saa koodia. Kampanjan taistelusta ei anneta koodia: joukkue on jokaisella oma.
- Kenttään voi liittää koko viestin: peli etsii koodin siitä (`ChallengeCode.Find`).
- Jos koodin versio on eri, peli sanoo ennen aloitusta, että taistelu voi poiketa. Eri alustojen koonnit voivat näyttää eri
  versioilta, vaikka säännöt olisivat samat: siksi "voi".
- "Uudelleen" pitää saman taistelun, kun se on päivän taistelu tai haaste. Tavallisessa tehtävässä arvotaan uusi kuten ennenkin.
  Tallennukseen tulee tieto tästä (`SavedGame.Fixed`).

## 4. Näkymät

- **Aloitussivu:** nappi "Päivän taistelu" ja alla tehtävä tai päivän tulos. Se ilmestyy, kun pelaaja on voittanut jonkin
  tehtävän **(oma valinta)**: ensimmäisellä kerralla sivulla on yksi selvä alku.
- **Päivän taistelun sivu:** päivä, tehtävä, tulos, "Pelaa" tai "Harjoittele" ja "Kopioi tulos".
- **Kaverin haaste** on tehtävälistassa, jossa se on tarjolla heti: haastettu kaveri voi olla uusi pelaaja. Sivulla on kenttä,
  "Liitä" ja "Pelaa".
- **Loppuraportti:** "Kopioi tulos" ja päivän taistelussa rivi, kirjautuiko tulos vai oliko se harjoitus.

Kopioitava teksti:

    No Man's Forest – päivän taistelu 27.12.2026
    Hylky: tehtävä suoritettu, 9:12
    1 kaatunut, 2 haavoittunutta
    Haaste: ABCDE-FGHJK

## 5. Ei kuulu tähän

Tulostaulu, putket ja palkinnot, muistutukset, linkit ja järjestelmän jakovalikko.
