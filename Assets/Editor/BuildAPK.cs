using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using System.IO;

public class BuildAPK : EditorWindow
{
    [MenuItem("Build/HIZLI APK AL 🚀", false, 1)]
    public static void ShowWindow()
    {
        // Özel bir pencere oluştur
        EditorWindow window = GetWindow(typeof(BuildAPK), false, "Hızlı APK Alma Aracı");
        window.minSize = new Vector2(350, 200);
        window.Show();
    }

    private void OnGUI()
    {
        GUILayout.Space(20);
        
        GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel);
        titleStyle.fontSize = 16;
        titleStyle.alignment = TextAnchor.MiddleCenter;
        
        GUILayout.Label("Otomatik APK Alma Aracı", titleStyle);
        
        GUILayout.Space(20);
        
        GUILayout.Label("Bu butona bastığınızda proje otomatik olarak derlenir.", EditorStyles.wordWrappedLabel);
        GUILayout.Label("APK dosyası projenizin içindeki 'Builds' klasörüne kaydedilir.", EditorStyles.wordWrappedLabel);
        
        GUILayout.Space(30);

        // Devasa yeşil bir buton
        GUI.backgroundColor = new Color(0.2f, 0.8f, 0.2f);
        GUIStyle btnStyle = new GUIStyle(GUI.skin.button);
        btnStyle.fontSize = 20;
        btnStyle.fontStyle = FontStyle.Bold;

        if (GUILayout.Button("APK'YI ŞİMDİ AL", btnStyle, GUILayout.Height(60)))
        {
            GUI.backgroundColor = Color.white;
            StartBuild();
        }
        GUI.backgroundColor = Color.white;
    }

    public static void StartBuild()
    {
        string[] scenes = { "Assets/Scenes/SampleScene.unity" };
        string outputFolder = "Builds";
        string outputPath = Path.Combine(outputFolder, "MagneticMayhem.apk");

        // Builds klasörünü oluştur
        if (!Directory.Exists(outputFolder))
        {
            Directory.CreateDirectory(outputFolder);
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        // Uygulama bilgileri
        PlayerSettings.productName = "Magnetic Mayhem";
        PlayerSettings.companyName = "GameDev";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        // Kullanıcıya bilgi ver
        EditorUtility.DisplayProgressBar("APK Derleniyor", "Lütfen bekleyin, bu işlem birkaç dakika sürebilir...", 0.5f);

        try
        {
            var report = BuildPipeline.BuildPlayer(options);

            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
                string fullPath = Path.GetFullPath(outputPath);
                Debug.Log("✅ APK Build Başarılı! Konum: " + fullPath);
                
                // Tamamlandığında pop-up göster ve klasörü Finder/Dosya Gezgini'nde aç
                EditorUtility.DisplayDialog("Başarılı!", "APK başarıyla oluşturuldu!\n\nKonum:\n" + fullPath, "Tamam");
                EditorUtility.RevealInFinder(fullPath);
            }
            else
            {
                Debug.LogError("❌ APK Build Başarısız! Hata sayısı: " + report.summary.totalErrors);
                EditorUtility.DisplayDialog("Hata!", "APK oluşturulurken hata oluştu. Lütfen Console'u kontrol edin.", "Tamam");
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }
}
