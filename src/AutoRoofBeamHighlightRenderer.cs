using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace VSRoofing;

public class AutoRoofBeamHighlightRenderer : IRenderer, IDisposable
{
	private readonly ICoreClientAPI capi;

	private readonly Matrixf modelMatrix = new Matrixf();

	private BlockPos targetPos;

	private MeshRef activeMeshRef;

	private string activeBeamKey;

	private BlockPos lastSelectedPos;

	private Vec3d lastHitPosition;

	private bool lastShiftKey;

	public double RenderOrder => 0.51;

	public int RenderRange => 24;

	public AutoRoofBeamHighlightRenderer(ICoreClientAPI capi)
	{
		this.capi = capi;
	}

	public void Invalidate()
	{
		lastSelectedPos = null;
		lastHitPosition = null;
	}

	public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
	{
		UpdateActiveHighlight();
		if (activeMeshRef != null)
		{
			IRenderAPI render = capi.Render;
			Vec3d cameraPos = capi.World.Player.Entity.CameraPos;
			modelMatrix.Identity();
			modelMatrix.Translate((double)targetPos.X - cameraPos.X, (double)targetPos.Y - cameraPos.Y, (double)targetPos.Z - cameraPos.Z);
			render.GlToggleBlend(blend: true);
			IStandardShaderProgram standardShaderProgram = render.PreparedStandardShader(targetPos.X, targetPos.Y, targetPos.Z);
			standardShaderProgram.Tex2D = capi.BlockTextureAtlas.AtlasTextures[0].TextureId;
			standardShaderProgram.ExtraGlow = 255;
			standardShaderProgram.ModelMatrix = modelMatrix.Values;
			standardShaderProgram.ViewMatrix = render.CameraMatrixOriginf;
			standardShaderProgram.ProjectionMatrix = render.CurrentProjectionMatrix;
			render.RenderMesh(activeMeshRef);
			standardShaderProgram.Stop();
			render.GlToggleBlend(blend: false);
		}
	}

	private void UpdateActiveHighlight()
	{
		IClientPlayer player = capi.World.Player;
		BlockSelection blockSelection = player?.CurrentBlockSelection;
		if ((object)blockSelection?.HitPosition != null)
		{
			IPlayerInventoryManager inventoryManager = player.InventoryManager;
			if (inventoryManager != null && inventoryManager.ActiveTool == EnumTool.Saw)
			{
				bool shiftKey = player.Entity.Controls.ShiftKey;
				if (shiftKey == lastShiftKey && blockSelection.Position.Equals(lastSelectedPos) && (shiftKey || IsSameHitPosition(blockSelection.HitPosition)))
				{
					return;
				}
				lastShiftKey = shiftKey;
				lastSelectedPos = blockSelection.Position.Copy();
				lastHitPosition = new Vec3d(blockSelection.HitPosition.X, blockSelection.HitPosition.Y, blockSelection.HitPosition.Z);
				if (!(capi.World.BlockAccessor.GetBlockEntity(blockSelection.Position) is IAutoRoofEntity autoRoofEntity))
				{
					ClearActiveHighlight();
					return;
				}
				MeshData meshData = ((!shiftKey) ? autoRoofEntity.GetBeamHighlightMesh(blockSelection.HitPosition.ToVec3f(), out var beamKey) : autoRoofEntity.GetHiddenBeamsHighlightMesh(out beamKey));
				if (meshData == null)
				{
					ClearActiveHighlight();
				}
				else if (!(beamKey == activeBeamKey) || !blockSelection.Position.Equals(targetPos))
				{
					ClearActiveHighlight();
					targetPos = blockSelection.Position.Copy();
					activeBeamKey = beamKey;
					activeMeshRef = capi.Render.UploadMesh(meshData);
				}
				return;
			}
		}
		ClearActiveHighlight();
		Invalidate();
	}

	private bool IsSameHitPosition(Vec3d hitPosition)
	{
		if (lastHitPosition != null && lastHitPosition.X == hitPosition.X && lastHitPosition.Y == hitPosition.Y)
		{
			return lastHitPosition.Z == hitPosition.Z;
		}
		return false;
	}

	private void ClearActiveHighlight()
	{
		targetPos = null;
		activeBeamKey = null;
		activeMeshRef?.Dispose();
		activeMeshRef = null;
	}

	public void Dispose()
	{
		ClearActiveHighlight();
	}
}
