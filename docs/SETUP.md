# Setup

## Requirements

- Unity **6000.6.10f1** (URP, new Input System). Unity packages install themselves from `Packages/manifest.json`.
- [Git LFS](https://git-lfs.com). Run `git lfs install` once before cloning.

## Asset Store packages

The enemy, shield, sword and some sounds come from the Asset Store. Their licences are personal and this repository is
public, so they are listed in `.gitignore`. Never commit them.

| Package | Publisher | Expected folder |
|---|---|---|
| Low Poly Axe Warrior | Search by name | `Assets/Axe Warrior/` |
| Low poly 3D wooden shield pack | Korzanowski | `Assets/Korzanowski/Wooden shield pack/` |
| Stylized Medieval Sword - Free | Otherworld Forge Studio | `Assets/OtherworldForge/MedievalSword/` |
| SwordSoundPack | Search by name | `Assets/SwordSoundPack/` |

1. Add the packages to your account on the Asset Store.
2. In Unity, open **Window → Package Manager → My Assets**, then **Download** and **Import** each one with everything selected.
3. Open `Assets/Scenes/SampleScene`, choose **Gyroslash → Asset'leri Sahneye Tak** and save the scene. This also converts the
   sword material to URP; without it the sword is pink.
4. Press Play. Press `F2` for mouse mode if you have no phone connected.

Without the packages the project still compiles and runs, but the enemy and sword models are missing or pink.

## Editor menus

| Menu | What it does |
|---|---|
| **Gyroslash → Asset'leri Sahneye Tak** | Places the Asset Store models and sounds in the scene |
| **Gyroslash → Telefon Test Sahnesini Kur** | Adds the phone and fight systems to the open scene |
| **Gyroslash → Arena Doku ve Materyallerini Üret** | Regenerates `Assets/Resources/Arena`, overwriting manual edits |

Notes on tuning the sword and swing detection are in [`Assets/Scripts/Phone/README.md`](../Assets/Scripts/Phone/README.md) (Turkish).

## Tests

In Unity: **Window → General → Test Runner → EditMode → Run All**.

On GitHub, `.github/workflows/unity-testleri.yml` compiles the project and runs the same tests on every pull request and push to
`main` that changes more than documentation. It needs three repository secrets under **Settings → Secrets and variables →
Actions**: `UNITY_LICENSE` (the full contents of `Unity_lic.ulf`), `UNITY_EMAIL` and `UNITY_PASSWORD`. Never put these in the
repository.

`Tools/compile-check.sh` compiles the scripts with Unity's own compiler without opening the editor. It needs a project that
Unity has opened at least once.
