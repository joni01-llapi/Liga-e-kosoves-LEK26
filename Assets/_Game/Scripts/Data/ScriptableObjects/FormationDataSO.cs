using UnityEngine;
using System.Collections.Generic;
using LEK26.DataTypes;

namespace LEK26.Data.ScriptableObjects
{
    /// <summary>
    /// Formation definitions with positional data for player placement on pitch.
    /// Provides relative positions (0-1 range) for each player position in a formation.
    /// </summary>
    [CreateAssetMenu(fileName = "NewFormation", menuName = "LEK26/Formation Data", order = 4)]
    public class FormationDataSO : ScriptableObject
    {
        [Header("Formation")]
        public Formation formationType = Formation.Custom433;
        public string formationName = "4-3-3";
        public int defenders = 4;
        public int midfielders = 3;
        public int forwards = 3;

        [Header("Base Positioning")]
        public Vector2 goalkeeperPosition = new Vector2(0f, 0f);

        [Header("Player Offsets")]
        public List<FormationPosition> positions = new List<FormationPosition>();

        /// <summary>
        /// Returns the relative position on pitch (x: width 0-1, y: length 0-1 where 0 is own goal).
        /// </summary>
        public Vector2 GetPosition(PlayerPosition playerPos, int indexInRole)
        {
            foreach (var pos in positions)
            {
                if (pos.role == playerPos && pos.index == indexInRole)
                    return new Vector2(pos.xPosition, pos.yPosition);
            }
            return Vector2.zero;
        }

        /// <summary>
        /// Initializes positions for the standard 4-3-3 formation.
        /// </summary>
        public void Initialize433()
        {
            positions.Clear();
            formationName = "4-3-3";
            defenders = 4; midfielders = 3; forwards = 3;

            // Goalkeeper
            positions.Add(new FormationPosition { role = PlayerPosition.Goalkeeper, index = 0, xPosition = 0.5f, yPosition = 0.03f });

            // Defense (LB, CB, CB, RB)
            positions.Add(new FormationPosition { role = PlayerPosition.LeftBack, index = 0, xPosition = 0.15f, yPosition = 0.25f });
            positions.Add(new FormationPosition { role = PlayerPosition.CenterBack, index = 0, xPosition = 0.38f, yPosition = 0.23f });
            positions.Add(new FormationPosition { role = PlayerPosition.CenterBack, index = 1, xPosition = 0.62f, yPosition = 0.23f });
            positions.Add(new FormationPosition { role = PlayerPosition.RightBack, index = 0, xPosition = 0.85f, yPosition = 0.25f });

            // Midfield (CDM, CM, CM)
            positions.Add(new FormationPosition { role = PlayerPosition.DefensiveMidfielder, index = 0, xPosition = 0.5f, yPosition = 0.38f });
            positions.Add(new FormationPosition { role = PlayerPosition.CentralMidfielder, index = 0, xPosition = 0.35f, yPosition = 0.48f });
            positions.Add(new FormationPosition { role = PlayerPosition.CentralMidfielder, index = 1, xPosition = 0.65f, yPosition = 0.48f });

            // Attack (LW, ST, RW)
            positions.Add(new FormationPosition { role = PlayerPosition.LeftMidfielder, index = 0, xPosition = 0.15f, yPosition = 0.72f }); // LW
            positions.Add(new FormationPosition { role = PlayerPosition.Striker, index = 0, xPosition = 0.5f, yPosition = 0.82f });
            positions.Add(new FormationPosition { role = PlayerPosition.RightMidfielder, index = 0, xPosition = 0.85f, yPosition = 0.72f }); // RW
        }

        /// <summary>
        /// Initializes positions for 4-4-2 formation.
        /// </summary>
        public void Initialize442()
        {
            positions.Clear();
            formationName = "4-4-2";
            defenders = 4; midfielders = 4; forwards = 2;

            positions.Add(new FormationPosition { role = PlayerPosition.Goalkeeper, index = 0, xPosition = 0.5f, yPosition = 0.03f });
            positions.Add(new FormationPosition { role = PlayerPosition.LeftBack, index = 0, xPosition = 0.15f, yPosition = 0.25f });
            positions.Add(new FormationPosition { role = PlayerPosition.CenterBack, index = 0, xPosition = 0.38f, yPosition = 0.23f });
            positions.Add(new FormationPosition { role = PlayerPosition.CenterBack, index = 1, xPosition = 0.62f, yPosition = 0.23f });
            positions.Add(new FormationPosition { role = PlayerPosition.RightBack, index = 0, xPosition = 0.85f, yPosition = 0.25f });
            positions.Add(new FormationPosition { role = PlayerPosition.LeftMidfielder, index = 0, xPosition = 0.12f, yPosition = 0.48f }); // LM
            positions.Add(new FormationPosition { role = PlayerPosition.CentralMidfielder, index = 0, xPosition = 0.38f, yPosition = 0.50f });
            positions.Add(new FormationPosition { role = PlayerPosition.CentralMidfielder, index = 1, xPosition = 0.62f, yPosition = 0.50f });
            positions.Add(new FormationPosition { role = PlayerPosition.RightMidfielder, index = 0, xPosition = 0.88f, yPosition = 0.48f }); // RM
            positions.Add(new FormationPosition { role = PlayerPosition.Striker, index = 0, xPosition = 0.38f, yPosition = 0.82f });
            positions.Add(new FormationPosition { role = PlayerPosition.Striker, index = 1, xPosition = 0.62f, yPosition = 0.82f });
        }

        /// <summary>
        /// Factory method to get formation by enum type.
        /// </summary>
        public static FormationDataSO GetFormation(Formation formationType)
        {
            FormationDataSO f = CreateInstance<FormationDataSO>();
            f.formationType = formationType;
            switch (formationType)
            {
                case Formation.Custom442: f.Initialize442(); break;
                case Formation.Custom433: f.Initialize433(); break;
                default: f.Initialize433(); break;
            }
            return f;
        }
    }

    [System.Serializable]
    public struct FormationPosition
    {
        public PlayerPosition role;
        public int index;      // duplicate role index (e.g., first CB = 0, second CB = 1)
        [Range(0f, 1f)] public float xPosition; // 0=left, 1=right
        [Range(0f, 1f)] public float yPosition; // 0=own goal, 1=opponent goal
    }
}
