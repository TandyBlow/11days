using UnityEngine.Rendering.Universal;

namespace KuwaharaURP {
	// Adapted from TxN/UnityURP_Kuwahara (MIT, (c) 2024 Anton).
	// Parameters live on the feature so batch capture does not depend on the volume framework.
	[System.Serializable]
	public class KuwaharaEffectRenderFeature : ScriptableRendererFeature {
		public RenderPassEvent RenderOrder = RenderPassEvent.BeforeRenderingPostProcessing;
		public bool EffectEnabled = true;
		public KuwaharaEffectType EffectType = KuwaharaEffectType.Basic;
		public int KernelSize = 5;
		public int MinKernelSize = 1;
		public int Passes = 1;
		public float NoiseFrequency = 10f;
		public bool AnimateKernelSize = false;
		public float SizeAnimationSpeed = 1f;
		public bool AnimateKernelOrigin = false;
		public float Sharpness = 8f;
		public float Hardness = 8f;
		public float ZeroCrossing = 0.58f;
		public bool UseZeta = false;
		public float Zeta = 1f;
		public float Alpha = 1f;

		KuwaharaEffectPass _pass;

		public override void Create() {
			_pass = new KuwaharaEffectPass { renderPassEvent = RenderOrder };
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) {
			_pass.effectEnabled = EffectEnabled;
			_pass.effectType = EffectType;
			_pass.kernelSize = KernelSize;
			_pass.minKernelSize = MinKernelSize;
			_pass.passes = Passes;
			_pass.noiseFrequency = NoiseFrequency;
			_pass.animateKernelSize = AnimateKernelSize;
			_pass.sizeAnimationSpeed = SizeAnimationSpeed;
			_pass.animateKernelOrigin = AnimateKernelOrigin;
			_pass.sharpness = Sharpness;
			_pass.hardness = Hardness;
			_pass.zeroCrossing = ZeroCrossing;
			_pass.useZeta = UseZeta;
			_pass.zeta = Zeta;
			_pass.alpha = Alpha;
			_pass.renderPassEvent = RenderOrder;
			renderer.EnqueuePass(_pass);
		}

		protected override void Dispose(bool disposing) {
			base.Dispose(disposing);
			_pass.DeInit();
		}
	}
}
