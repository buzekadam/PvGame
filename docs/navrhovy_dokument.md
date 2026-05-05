# Návrhový dokument – MUD Textové RPG (Hradní žalář)

## Rozdělení práce ve dvojici

| Člen | Zodpovědnost |
|------|--------------|
| Člen 1 | Serverová logika (Server.cs, GameEngine.cs), komunikační protokol, herní mechaniky (souboj, obchodování), logování, testování |
| Člen 2 | Herní svět (world.json, npcs.json, items.json, dialogs.json), klientská aplikace, perzistence hráče, dokumentace |

---

## Návrh architektury

```text
┌─────────────────────────────────────────────────────┐
│                    PvServer                          │
│                                                      │
│  Program.cs ──► Config.cs ──► Server.cs              │
│                                    │                 │
│                               GameEngine.cs          │
│                                    │                 │
│              ┌─────────────────────┼──────────┐      │
│              │                     │          │      │
│          GameWorld.cs         PlayerSave.cs   │      │
│          (načítání dat)       (perzistence)   │      │
│              │                     │          │      │
│              ▼                     ▼          ▼      │
│     ┌────────────────┐    ┌──────────┐               │
│     │ Data/ (JSON)   │    │ Saves/   │               │
│     │ world.json     │    │ hrdina.json│             │
│     │ npcs.json      │    │ stats.json│              │
│     │ items.json     │    └──────────┘               │
│     │ dialogs.json   │                               │
│     │ shops.json     │         Logger.cs ──► Logs/    │
│     └────────────────┘                               │
└─────────────────────────────────────────────────────┘

┌─────────────────────────────┐
│         PvClient            │
│  Program.cs                 │
│  - TCP spojení se serverem  │
│  - Přijímání zpráv          │
│  - Odesílání příkazů        │
│  - Barevný výstup           │
│  client_config.json         │
└─────────────────────────────┘
```

### Modely (PvServer/Models/)

| Třída | Popis |
|-------|-------|
| `Room` | Místnost s Id, Názvem, Popisem, Východy, Předměty, NpcIds, IsLocked, LockCondition |
| `Player` | Hráč s HP, Útokem, Obranou, Zlatem, Inventářem (Bez autentizačních dat) |
| `Item` | Předmět s Typem (zbraň/zbroj/spotřební/úkolový/klíč/ostatní), Hodnotou, Efektem |
| `Npc` | NPC s bojovými statistikami, DialogId, ShopId, Kořistí (Loot) |
| `DialogTree` | Stromový dialog s uzly a možnostmi |
| `Shop` | Obchod s inventářem a násobitelem pro výkup |

---

## Popis komunikace mezi klientem a serverem

### Protokol
- **Transport:** TCP (raw socket)
- **Formát zpráv:** Textové řádky ukončené `\r\n` (kompatibilní s telnetem)
- **Kódování:** UTF-8
- **Směr:** Plný duplex – server i klient mohou odesílat zprávy kdykoliv

### Fáze komunikace

#### 1. Přihlášení
```text
Server → "=== Vítejte v Hradním žaláři! ==="
Server → "Zadejte své jméno:"
Klient → "TestHero"
Server → "Vítej, TestHero! Jsi nový dobrodruh."
```

#### 2. Herní příkazy
```text
Klient → "go north"
Server → "--- Kamenná chodba ---"
Server → "Dlouhá kamenná chodba..."
Server → "Východy: south, east, north"
Server → "NPC zde: Drunk Guard"

Klient → "talk guard"
Server → "Opilý strážný mumlá: '*škyt* Kdo tam?'"
Server → "  1) Kudy vede cesta ven?"
Server → "  2) To je jedno."
Server → "Zadejte svou volbu:"
Klient → "1"
Server → "Na severu je strážní věž, dej si pozor na gobliny..."

Klient → "attack goblin"
Server → "Zaútočil jsi na Goblin Scout! Způsobil jsi 12 poškození."
Server → "Goblin Scout vrací útok! Způsobil ti 5 poškození."
Server → "Tvé HP: 45/50 | Goblin Scout HP: 18/30"
```

#### 3. Komunikace pro více hráčů
```text
Klient A → "say Ahoj všichni!"
Server → Klient A: "[Místnost] Ty: Ahoj všichni!"
Server → Klient B: "[Místnost] TestHero: Ahoj všichni!"

Klient A → "shout Kdo je online?"
Server → všichni: "[Křik] TestHero: Kdo je online?"
```

---

## Náčrt herního světa

### Téma
Útěk z rozpadajícího se hradu obleženého nepřátelskou armádou a démony. Hráč se probudí v žaláři a musí najít cestu ven.

### Mapa (12 místností)

```text
                    Severní věž
                        |
Temný žalář ── Chodba ── Strážní věž ── Hradby
                  |
             Zbrojnice ── Kuchyně ── Velká síň ── Nádvoří ── Hlavní brána [BOSS]
                                        |
                                   Knihovna [🔒] ── Alchymistická laboratoř
```

### NPC Postavy (9)

| NPC | Místnost | Typ | Funkce |
|-----|----------|-----|--------|
| Umírající vězeň | Žalář | Dialog | Příběhové nápovědy |
| Opilý strážný | Chodba | Dialog | Informace o hradu |
| Gobliní průzkumník | Strážní věž | Nepřítel | HP 30, Útok 8 |
| Orkský válečník | Hradby | Nepřítel | HP 45, Útok 12 |
| Kuchařka Marta | Kuchyně | Obchodník | Prodává jídlo a lektvary |
| Rytíř Aldric | Velká síň | Dialog | Nápovědy k úkolům |
| Knihovník Erasmus | Knihovna | Dialog | Informace o artefaktech |
| Alchymista Zoran | Alchymistická laboratoř | Obchodník | Prodává lektvary |
| Hradní démon | Hlavní brána | Boss | HP 80, Útok 18 |

### Předměty (13)

| Předmět | Typ | Efekt |
|---------|-----|-------|
| Starý klíč | klíč | Odemyká knihovnu |
| Ocelový meč | zbraň | +10 útok |
| Dřevěný štít | zbroj | +5 obrana |
| Lektvar zdraví | spotřební | +30 HP |
| Lektvar síly | spotřební | +5 útok na 3 tahy |
| Královská pečeť | úkolový | Artefakt k bráně |
| Magický krystal | úkolový | Artefakt k bráně |
| Svitek síly | spotřební | Trvalý +3 útok |
| ... a další | | |

---

## Cíl hry (P1)

1. Najít **Královskou pečeť** (Velká síň)
2. Najít **Magický krystal** (Severní věž)
3. Odemknout **Hlavní bránu** (oba artefakty)
4. Porazit **Hradního démona** u brány
5. → **HRA DOKONČENA** → uloženo do žebříčku

---

## Volba herních mechanik

| # | Mechanika | Zdůvodnění |
|---|-----------|------------|
| M1 | Komunikace hráčů | `say` (místnost), `shout` (globální), upozornění na připojení/odpojení |
| M2 | Souboj s NPC | Tahový souboj, kořist, statistiky – základní RPG mechanika |
| M4 | Obchodování | Ekonomika (zlato), obchodníci v kuchyni a laboratoři |
| M5 | Větvené dialogy | Stromové dialogy ze souborů s volbami hráče |
| M11 | Zamčené místnosti | Knihovna (klíč), Hlavní brána (2 artefakty) |

---

## Formát externích souborů

Všechna herní data jsou ve formátu **JSON**:

| Soubor | Obsah |
|--------|-------|
| `world.json` | Místnosti, východy, propojení, zámky |
| `npcs.json` | NPC s bojovými statistikami, kořistí, odkazy na dialogy/obchody |
| `items.json` | Předměty s typy, hodnotami, efekty |
| `dialogs.json` | Stromové dialogy (uzly + možnosti) |
| `shops.json` | Inventáře obchodů |
| `server_config.json` | Port, cesty, nastavení serveru |
| `client_config.json` | IP, port pro klienta |

### Konfigurace vs. Zdroje vs. Externí soubory

- **Konfigurace:** `server_config.json`, `client_config.json` – nastavení aplikace
- **Herní data (externí):** `world.json`, `npcs.json`, `items.json`, `dialogs.json`, `shops.json` – obsah hry upravitelný bez rekompilace
- **Uživatelská data:** `Saves/*.json` (uložené hry), `Logs/*.log` (logy)
