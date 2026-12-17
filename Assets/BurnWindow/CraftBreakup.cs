using System.Collections.Generic;
using UnityEngine;

namespace BurnWindow
{
    internal sealed class CraftBreakup
    {
        private const string SectionPrefix = "Breakaway ";
        private const string WingPrefix = "Breakaway wing ";
        private readonly Transform model;
        private readonly TitanTerrain terrain;
        private readonly List<Piece> pieces = new();

        internal int DetachedCount { get; private set; }

        internal CraftBreakup(Transform model, TitanTerrain terrain)
        {
            this.model = model;
            this.terrain = terrain;
            foreach (Transform child in model)
            {
                if (child.name.StartsWith(SectionPrefix, System.StringComparison.Ordinal))
                    pieces.Add(new Piece(child));
            }
        }

        internal static Transform Section(Transform model, string name, bool wing = false) =>
            TitanGeometry.Group((wing ? WingPrefix : SectionPrefix) + name, model);

        internal void ShedWing(Vector3 contact, Vector3 drift)
        {
            bool right = model.InverseTransformPoint(contact).x >= 0f;
            foreach (Piece piece in pieces)
            {
                if (!piece.Node.name.StartsWith(WingPrefix, System.StringComparison.Ordinal))
                    continue;
                Vector3 center = piece.Node.TransformPoint(piece.Pivot);
                if ((model.InverseTransformPoint(center).x >= 0f) != right)
                    continue;

                Vector3 outward = model.right * (right ? 1f : -1f);
                Release(piece, drift + outward * 12f + Vector3.up * 3f, 4.5f, ground: false);
                return;
            }
        }

        internal void Scatter(Vector3 drift, bool ground)
        {
            foreach (Piece piece in pieces)
            {
                if (piece.Detached)
                    continue;

                Vector3 outward = piece.Node.TransformPoint(piece.Pivot) - model.position;
                outward.y *= .3f;
                Vector3 direction = (outward.normalized + Random.onUnitSphere * .47f).normalized;
                float speed = Random.Range(12f, 27f);
                Vector3 velocity = drift * (ground ? .26f : .68f) + direction * speed;
                if (ground)
                    velocity.y = Random.Range(9f, 19f);
                Release(piece, velocity, ground ? 4.8f : 4f, ground);
            }
        }

        private void Release(Piece piece, Vector3 velocity, float lifetime, bool ground)
        {
            piece.Center = piece.Node.TransformPoint(piece.Pivot);
            if (ground)
                piece.Center.y = Mathf.Max(piece.Center.y, terrain.Surface(piece.Center.x, piece.Center.z) + .55f);
            piece.Node.SetParent(model.parent, true);
            piece.Rotation = piece.Node.rotation;
            piece.Velocity = velocity;
            piece.Spin = Random.onUnitSphere * Random.Range(130f, 320f);
            piece.Lifetime = lifetime;
            piece.Detached = true;
            piece.Pose();
            DetachedCount++;
        }

        internal void Step(float dt)
        {
            foreach (Piece piece in pieces)
            {
                if (!piece.Detached || piece.Lifetime <= 0f)
                    continue;
                piece.Lifetime -= dt;
                if (piece.Lifetime <= 0f)
                {
                    piece.Node.gameObject.SetActive(false);
                    continue;
                }

                Vector3 next = piece.Center + piece.Velocity * dt;
                if (terrain != null)
                {
                    piece.Velocity += Vector3.down * (22f * dt);
                    float floor = terrain.Surface(next.x, next.z) + .46f;
                    if (next.y < floor)
                    {
                        next.y = floor;
                        piece.Velocity.x *= .65f;
                        piece.Velocity.z *= .65f;
                        piece.Velocity.y = Mathf.Max(0f, -piece.Velocity.y * .31f - .85f);
                        piece.Spin *= .57f;
                    }
                }

                piece.Center = next;
                piece.Rotation = Quaternion.Euler(piece.Spin * dt) * piece.Rotation;
                piece.Pose();
            }
        }

        internal void Reset()
        {
            if (DetachedCount == 0)
                return;

            foreach (Piece piece in pieces)
            {
                if (!piece.Detached)
                    continue;
                piece.Node.SetParent(model, false);
                piece.Node.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                piece.Node.gameObject.SetActive(true);
                piece.Detached = false;
            }
            DetachedCount = 0;
        }

        private sealed class Piece
        {
            internal readonly Transform Node;
            internal readonly Vector3 Pivot;
            internal Vector3 Center;
            internal Vector3 Velocity;
            internal Quaternion Rotation;
            internal Vector3 Spin;
            internal float Lifetime;
            internal bool Detached;

            internal Piece(Transform node)
            {
                Node = node;
                Renderer[] renderers = node.GetComponentsInChildren<Renderer>();
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);
                Pivot = node.InverseTransformPoint(bounds.center);
            }

            internal void Pose() => Node.SetPositionAndRotation(Center - Rotation * Pivot, Rotation);
        }
    }
}
