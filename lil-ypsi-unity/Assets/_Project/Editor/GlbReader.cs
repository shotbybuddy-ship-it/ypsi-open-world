using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace LilYpsi.EditorTools
{
    /// <summary>
    /// Reads the web game's .glb models. Their parts are named "model|material", so each model comes
    /// back as one mesh with one section per material. Colours and textures are not read.
    /// </summary>
    static class GlbReader
    {
        public class Model
        {
            public Mesh mesh;
            public string[] materials;
        }

        class Section
        {
            public readonly List<Vector3> vertices = new(), normals = new();
            public readonly List<int> triangles = new();
        }

        public static Dictionary<string, Model> Read(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            if (BitConverter.ToUInt32(file, 0) != 0x46546C67) throw new InvalidDataException(path + " is not a .glb file");
            int jsonLength = BitConverter.ToInt32(file, 12);
            JObject json = JObject.Parse(Encoding.UTF8.GetString(file, 20, jsonLength));
            int data = 20 + jsonLength + 8;

            var models = new SortedDictionary<string, SortedDictionary<string, Section>>(StringComparer.Ordinal);
            foreach (JToken root in json["scenes"][0]["nodes"]) Visit((int)root, Matrix4x4.identity, null);
            return models.ToDictionary(m => m.Key, m => Combine(m.Key, m.Value));

            void Visit(int index, Matrix4x4 parent, string model)
            {
                JToken node = json["nodes"][index];
                Matrix4x4 place = parent * Placement(node);
                string name = (string)node["name"] ?? "";
                if (name.Contains('|')) model = name.Split('|')[0];
                if (node["mesh"] != null && model != null)
                    foreach (JToken part in json["meshes"][(int)node["mesh"]]["primitives"]) AddPart(part, place, model);
                if (node["children"] != null)
                    foreach (JToken child in node["children"]) Visit((int)child, place, model);
            }

            void AddPart(JToken part, Matrix4x4 place, string model)
            {
                string material = part["material"] == null ? "none" : (string)json["materials"][(int)part["material"]]["name"];
                if (!models.TryGetValue(model, out var sections)) models[model] = sections = new(StringComparer.Ordinal);
                if (!sections.TryGetValue(material, out Section s)) sections[material] = s = new Section();

                int first = s.vertices.Count;
                Matrix4x4 turn = place.inverse.transpose;
                // glTF's z points the other way from Unity's, which also flips each triangle.
                foreach (Vector3 v in Vectors((int)part["attributes"]["POSITION"])) s.vertices.Add(Flip(place.MultiplyPoint3x4(v)));
                foreach (Vector3 n in Vectors((int)part["attributes"]["NORMAL"])) s.normals.Add(Flip(turn.MultiplyVector(n)).normalized);
                float[] order = Numbers((int)part["indices"], out _);
                for (int i = 0; i + 2 < order.Length; i += 3)
                {
                    s.triangles.Add(first + (int)order[i]);
                    s.triangles.Add(first + (int)order[i + 2]);
                    s.triangles.Add(first + (int)order[i + 1]);
                }
            }

            IEnumerable<Vector3> Vectors(int accessor)
            {
                float[] n = Numbers(accessor, out int size);
                for (int i = 0; i < n.Length; i += size) yield return new Vector3(n[i], n[i + 1], n[i + 2]);
            }

            float[] Numbers(int accessor, out int size)
            {
                JToken a = json["accessors"][accessor], view = json["bufferViews"][(int)a["bufferView"]];
                size = (string)a["type"] switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, _ => 4 };
                int type = (int)a["componentType"], count = (int)a["count"];
                int bytes = type is 5120 or 5121 ? 1 : type is 5122 or 5123 ? 2 : 4;
                int stride = (int?)view["byteStride"] ?? bytes * size;
                int start = data + ((int?)view["byteOffset"] ?? 0) + ((int?)a["byteOffset"] ?? 0);
                bool scaled = (bool?)a["normalized"] ?? false;

                var result = new float[count * size];
                for (int i = 0; i < count; i++)
                    for (int k = 0; k < size; k++)
                    {
                        int at = start + i * stride + k * bytes;
                        result[i * size + k] = type switch
                        {
                            5120 => scaled ? Mathf.Max(-1f, (sbyte)file[at] / 127f) : (sbyte)file[at],
                            5121 => scaled ? file[at] / 255f : file[at],
                            5122 => scaled ? Mathf.Max(-1f, BitConverter.ToInt16(file, at) / 32767f) : BitConverter.ToInt16(file, at),
                            5123 => scaled ? BitConverter.ToUInt16(file, at) / 65535f : BitConverter.ToUInt16(file, at),
                            5125 => BitConverter.ToUInt32(file, at),
                            _ => BitConverter.ToSingle(file, at),
                        };
                    }
                return result;
            }
        }

        static Vector3 Flip(Vector3 v) => new(v.x, v.y, -v.z);

        static Matrix4x4 Placement(JToken node)
        {
            if (node["matrix"] is JArray m)
            {
                var matrix = new Matrix4x4();
                for (int i = 0; i < 16; i++) matrix[i] = (float)m[i];
                return matrix;
            }
            JToken t = node["translation"], r = node["rotation"], s = node["scale"];
            return Matrix4x4.TRS(
                t == null ? Vector3.zero : new Vector3((float)t[0], (float)t[1], (float)t[2]),
                r == null ? Quaternion.identity : new Quaternion((float)r[0], (float)r[1], (float)r[2], (float)r[3]),
                s == null ? Vector3.one : new Vector3((float)s[0], (float)s[1], (float)s[2]));
        }

        static Model Combine(string name, SortedDictionary<string, Section> sections)
        {
            var mesh = new Mesh { name = name };
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            foreach (Section s in sections.Values) { vertices.AddRange(s.vertices); normals.AddRange(s.normals); }
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = sections.Count;
            int section = 0, first = 0;
            foreach (Section s in sections.Values)
            {
                mesh.SetTriangles(s.triangles, section++, true, first);
                first += s.vertices.Count;
            }
            return new Model { mesh = mesh, materials = sections.Keys.ToArray() };
        }
    }
}
