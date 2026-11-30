
using UnityEngine;
using UnityEngine.UI;

public class MinimapFogOfWar : MonoBehaviour
{
    public RawImage fogImage;
    public Transform player;
    public Camera minimapCamera;
    public MinimapManager minimapManager;

    public int textureSize = 512;
    public float revealRadius = 5f;

    // One fog texture for each map
    private Texture2D[] fogTextures;

    private int currentMap = -1;

    // CPU copy of each fog texture, so revealing never reads back from the GPU texture
    private Color32[][] fogPixels;

    // Last reveal centre per map: standing still reveals nothing new, so skip the work
    private Vector2Int[] lastCenter;

    void Start()
    {
        int mapCount = minimapManager.mapLocations.Length;

        fogTextures = new Texture2D[mapCount];
        fogPixels = new Color32[mapCount][];
        lastCenter = new Vector2Int[mapCount];

        // Create a separate black texture for every map
        for (int map = 0; map < mapCount; map++)
        {
            Texture2D texture = new Texture2D(
                textureSize,
                textureSize,
                TextureFormat.RGBA32,
                false
            );

            Color[] pixels = new Color[textureSize * textureSize];

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.black;
            }

            texture.SetPixels(pixels);
            texture.Apply();

            fogTextures[map] = texture;
            fogPixels[map] = texture.GetPixels32();
            lastCenter[map] = new Vector2Int(int.MinValue, int.MinValue);
        }

        fogImage.color = Color.white;
    }

    void Update()
    {
        if (minimapManager == null ||
            minimapCamera == null ||
            player == null)
        {
            return;
        }

        int mapIndex = minimapManager.currentMapIndex;

        if (mapIndex < 0 || mapIndex >= fogTextures.Length)
            return;

        // Switch to the correct fog texture
        if (currentMap != mapIndex)
        {
            currentMap = mapIndex;
            fogImage.texture = fogTextures[currentMap];
        }

        RevealArea();
    }

    void RevealArea()
    {
        Texture2D fogTexture = fogTextures[currentMap];

        // Find the player's position on the minimap
        Vector3 screenPosition =
            minimapCamera.WorldToViewportPoint(player.position);

        if (screenPosition.z <= 0)
            return;

        int centerX = Mathf.RoundToInt(
            screenPosition.x * textureSize
        );

        int centerY = Mathf.RoundToInt(
            screenPosition.y * textureSize
        );

        // Same spot as last time: nothing new to reveal
        Vector2Int center = new Vector2Int(centerX, centerY);
        if (center == lastCenter[currentMap])
            return;
        lastCenter[currentMap] = center;

        Color32[] pixels = fogPixels[currentMap];
        bool changed = false;

        // Convert world units to texture pixels
        float pixelsPerUnit =
            textureSize / (minimapCamera.orthographicSize * 2f);

        int radius = Mathf.RoundToInt(
            revealRadius * pixelsPerUnit
        );

        // Reveal a circular area around the player
        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                if (x * x + y * y > radius * radius)
                    continue;

                int pixelX = centerX + x;
                int pixelY = centerY + y;

                if (pixelX >= 0 && pixelX < textureSize &&
                    pixelY >= 0 && pixelY < textureSize)
                {
                    int index = pixelY * textureSize + pixelX;
                    if (pixels[index].a != 0)
                    {
                        pixels[index] = new Color32(0, 0, 0, 0);
                        changed = true;
                    }
                }
            }
        }

        // Only upload to the GPU when something was actually revealed
        if (changed)
        {
            fogTexture.SetPixels32(pixels);
            fogTexture.Apply(false);
        }
    }

    void OnDestroy()
    {
        if (fogTextures == null)
            return;

        foreach (Texture2D texture in fogTextures)
        {
            if (texture != null)
                Destroy(texture);
        }
    }
}
