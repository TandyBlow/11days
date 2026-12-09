using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KuwaharaURP {
	// Adapted from TxN/UnityURP_Kuwahara (MIT, (c) 2024 Anton). URP 14 batch capture reads
	// parameters from the renderer feature instead of the volume framework.
	[System.Serializable]
	public sealed class KuwaharaEffectPass : ScriptableRenderPass {
		RenderTargetIdentifier _source;
		RenderTargetIdentifier _destinationA;
		RenderTargetIdentifier _destinationB;
		RenderTargetIdentifier _latestDest;

		RenderTargetIdentifier _structureTensor;
		RenderTargetIdentifier _eigenvectors1;
		RenderTargetIdentifier _eigenvectors2;

		readonly int _stensorID		  = Shader.PropertyToID("_StructureTensor");
		readonly int _eigenvectors1ID = Shader.PropertyToID("_Eigenvectors1");
		readonly int _eigenvectors2ID = Shader.PropertyToID("_Eigenvectors2");

		readonly int temporaryRTIdA   = Shader.PropertyToID("_TempRT");
		readonly int temporaryRTIdB   = Shader.PropertyToID("_TempRTB");

		public bool effectEnabled = true;
		public KuwaharaEffectType effectType = KuwaharaEffectType.Basic;
		public int kernelSize = 5;
		public int minKernelSize = 1;
		public int passes = 1;
		public float noiseFrequency = 10f;
		public bool animateKernelSize = false;
		public float sizeAnimationSpeed = 1f;
		public bool animateKernelOrigin = false;
		public float sharpness = 8f;
		public float hardness = 8f;
		public float zeroCrossing = 0.58f;
		public bool useZeta = false;
		public float zeta = 1f;
		public float alpha = 1f;

		Material _effectMaterial;
		KuwaharaEffectType _materialType;

		public KuwaharaEffectPass() {
			renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
		}

		public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData) {
			RenderTextureDescriptor descriptor = renderingData.cameraData.cameraTargetDescriptor;
			descriptor.depthBufferBits = 0;

			var renderer = renderingData.cameraData.renderer;
			_source = renderer.cameraColorTarget;

			cmd.GetTemporaryRT(temporaryRTIdA, descriptor, FilterMode.Bilinear);
			_destinationA = new RenderTargetIdentifier(temporaryRTIdA);
			cmd.GetTemporaryRT(temporaryRTIdB, descriptor, FilterMode.Bilinear);
			_destinationB = new RenderTargetIdentifier(temporaryRTIdB);

			if (effectEnabled && effectType == KuwaharaEffectType.Anisotropic) {
				cmd.GetTemporaryRT(_stensorID, descriptor, FilterMode.Bilinear);
				_structureTensor = new RenderTargetIdentifier(_stensorID);
				cmd.GetTemporaryRT(_eigenvectors1ID, descriptor, FilterMode.Bilinear);
				_eigenvectors1 = new RenderTargetIdentifier(_eigenvectors1ID);
				cmd.GetTemporaryRT(_eigenvectors2ID, descriptor, FilterMode.Bilinear);
				_eigenvectors2 = new RenderTargetIdentifier(_eigenvectors2ID);
			}
		}

		public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData) {
			if (renderingData.cameraData.isSceneViewCamera) return;

			CommandBuffer cmd = CommandBufferPool.Get("Kuwahara");
			cmd.Clear();

			void BlitTo(Material mat, int pass = 0) {
				var first = _latestDest;
				var last = first == _destinationA ? _destinationB : _destinationA;
				Blit(cmd, first, last, mat, pass);
				_latestDest = last;
			}

			void RenderPasses(int passCount) {
				for (int i = 0; i < passCount; ++i) BlitTo(_effectMaterial);
			}

			_latestDest = _source;

			if (effectEnabled) {
				int passCount = Mathf.Clamp(passes, 1, 4);
				switch (effectType) {
					case KuwaharaEffectType.Basic:
						SetupBasic();
						RenderPasses(passCount);
						break;
					case KuwaharaEffectType.Generalized:
						SetupGeneralized();
						RenderPasses(passCount);
						break;
					case KuwaharaEffectType.Anisotropic:
						SetupAnisotropic();
						Blit(cmd, _source, _structureTensor, _effectMaterial, 0);
						Blit(cmd, _structureTensor, _eigenvectors1, _effectMaterial, 1);
						Blit(cmd, _eigenvectors1, _eigenvectors2, _effectMaterial, 2);
						cmd.SetGlobalTexture("_TFM", _eigenvectors2);
						for (int i = 0; i < passCount; ++i) BlitTo(_effectMaterial, 3);
						break;
				}
			}

			Blit(cmd, _latestDest, _source);
			context.ExecuteCommandBuffer(cmd);
			CommandBufferPool.Release(cmd);
		}

		void SetupBasic() {
			if (_materialType != KuwaharaEffectType.Basic || !_effectMaterial) {
				if (_effectMaterial) Object.Destroy(_effectMaterial);
				_effectMaterial = new Material(Resources.Load<Shader>("Shaders/Kuwahara"));
				_materialType = KuwaharaEffectType.Basic;
			}
			_effectMaterial.SetInt("_KernelSize", kernelSize);
			_effectMaterial.SetInt("_MinKernelSize", minKernelSize);
			_effectMaterial.SetInt("_AnimateSize", animateKernelSize ? 1 : 0);
			_effectMaterial.SetFloat("_SizeAnimationSpeed", sizeAnimationSpeed);
			_effectMaterial.SetFloat("_NoiseFrequency", noiseFrequency);
			_effectMaterial.SetInt("_AnimateOrigin", animateKernelOrigin ? 1 : 0);
		}

		void SetupGeneralized() {
			if (_materialType != KuwaharaEffectType.Generalized || !_effectMaterial) {
				if (_effectMaterial) Object.Destroy(_effectMaterial);
				_effectMaterial = new Material(Resources.Load<Shader>("Shaders/GeneralizedKuwahara"));
				_materialType = KuwaharaEffectType.Generalized;
			}
			_effectMaterial.SetInt("_KernelSize", kernelSize);
			_effectMaterial.SetInt("_N", 8);
			_effectMaterial.SetFloat("_Q", sharpness);
			_effectMaterial.SetFloat("_Hardness", hardness);
			_effectMaterial.SetFloat("_ZeroCrossing", zeroCrossing);
			_effectMaterial.SetFloat("_Zeta", useZeta ? zeta : 2.0f / (kernelSize / 2.0f));
		}

		void SetupAnisotropic() {
			if (_materialType != KuwaharaEffectType.Anisotropic || !_effectMaterial) {
				if (_effectMaterial) Object.Destroy(_effectMaterial);
				_effectMaterial = new Material(Resources.Load<Shader>("Shaders/AnisotropicKuwahara"));
				_materialType = KuwaharaEffectType.Anisotropic;
			}
			_effectMaterial.SetInt("_KernelSize", kernelSize);
			_effectMaterial.SetInt("_N", 8);
			_effectMaterial.SetFloat("_Q", sharpness);
			_effectMaterial.SetFloat("_Hardness", hardness);
			_effectMaterial.SetFloat("_ZeroCrossing", zeroCrossing);
			_effectMaterial.SetFloat("_Alpha", alpha);
			_effectMaterial.SetFloat("_Zeta", useZeta ? zeta : 2.0f / (kernelSize / 2.0f));
		}

		public override void OnCameraCleanup(CommandBuffer cmd) {
			cmd.ReleaseTemporaryRT(temporaryRTIdA);
			cmd.ReleaseTemporaryRT(temporaryRTIdB);
			cmd.ReleaseTemporaryRT(_stensorID);
			cmd.ReleaseTemporaryRT(_eigenvectors1ID);
			cmd.ReleaseTemporaryRT(_eigenvectors2ID);
		}

		public void DeInit() {
			if (_effectMaterial) {
				Object.Destroy(_effectMaterial);
				_effectMaterial = null;
			}
		}
	}
}
