using UnityEngine;

namespace Suburbia.Voxel
{
    public sealed class EditPreview : MonoBehaviour
    {
        private Transform _destroyPreview;
        private Transform _placePreview;
        private Material _previewMaterial;

        private void Awake()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            _previewMaterial = new Material(shader)
            {
                color = new Color(0.9f, 0.95f, 1f, 0.2f)
            };

            _destroyPreview = CreatePrimitivePreview("DestroyPreview", PrimitiveType.Sphere);
            _placePreview = CreatePrimitivePreview("PlacePreview", PrimitiveType.Cube);
            Hide();
        }

        public void ShowDestroy(Vector3Int centerVoxel, int brushRadius)
        {
            _placePreview.gameObject.SetActive(false);
            _destroyPreview.gameObject.SetActive(true);

            float worldDiameter = (brushRadius + 0.5f) * GameConfig.VoxelWorldSize * 2f;
            _destroyPreview.position = VoxelMath.VoxelToWorldCenter(centerVoxel);
            _destroyPreview.localScale = Vector3.one * worldDiameter;
        }

        public void ShowPlace(Vector3Int voxel)
        {
            _destroyPreview.gameObject.SetActive(false);
            _placePreview.gameObject.SetActive(true);

            _placePreview.position = VoxelMath.VoxelToWorldCenter(voxel);
            _placePreview.localScale = Vector3.one * (GameConfig.VoxelWorldSize * 1.01f);
        }

        public void Hide()
        {
            if (_destroyPreview != null)
            {
                _destroyPreview.gameObject.SetActive(false);
            }

            if (_placePreview != null)
            {
                _placePreview.gameObject.SetActive(false);
            }
        }

        private Transform CreatePrimitivePreview(string objectName, PrimitiveType primitiveType)
        {
            GameObject preview = GameObject.CreatePrimitive(primitiveType);
            preview.name = objectName;
            preview.transform.SetParent(transform, false);

            Collider collider = preview.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }

            preview.layer = LayerMask.NameToLayer("Ignore Raycast");

            Renderer renderer = preview.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = _previewMaterial;

            return preview.transform;
        }

        private void OnDestroy()
        {
            if (_previewMaterial != null)
            {
                Destroy(_previewMaterial);
            }
        }
    }
}
